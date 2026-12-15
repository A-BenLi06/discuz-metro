using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DiscuzAssistant.Services;
using Windows.Graphics.Imaging;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.Core;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 站点与版块图标的下载、格式校验（含 ICO→PNG 转码）与本地磁盘/内存缓存。
    /// </summary>
    internal static class IconCache
    {
        internal sealed class NormalizedIcon
        {
            public string Extension;
            public byte[] Bytes;
        }

        private const int MaxIconBytes = 1024 * 1024;
        private const int DownloadTimeoutSeconds = 10;
        private static readonly TimeSpan NegativeCacheDuration = TimeSpan.FromMinutes(10);

        private static readonly object _sync = new object();
        private static readonly SemaphoreSlim _downloadLimit = new SemaphoreSlim(4, 4);
        private static readonly SemaphoreSlim _diskInitLock = new SemaphoreSlim(1, 1);

        private static readonly Dictionary<string, Uri> _mem = new Dictionary<string, Uri>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Task<Uri>> _inflight = new Dictionary<string, Task<Uri>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, DateTimeOffset> _failed = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        private static Dictionary<string, string> _diskIndex;

        private static int _certVersion = -1;
        private static HttpBaseProtocolFilter _proxyFilter;
        private static HttpClient _proxyClient;
        private static HttpBaseProtocolFilter _directFilter;
        private static HttpClient _directClient;

        public static bool TryGetMemoryCached(string url, out Uri localUri)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                localUri = null;
                return false;
            }
            lock (_sync)
            {
                return _mem.TryGetValue(url, out localUri);
            }
        }

        public static Task<Uri> ResolveAsync(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return Task.FromResult<Uri>(null);
            }

            Uri testUri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out testUri) ||
                (testUri.Scheme != "http" && testUri.Scheme != "https"))
            {
                return Task.FromResult<Uri>(null);
            }
            if (IsUnsupportedExtension(testUri.AbsolutePath))
            {
                return Task.FromResult<Uri>(null);
            }

            Task<Uri> existing;
            lock (_sync)
            {
                Uri cached;
                if (_mem.TryGetValue(url, out cached))
                {
                    return Task.FromResult(cached);
                }

                DateTimeOffset failedAt;
                if (_failed.TryGetValue(url, out failedAt))
                {
                    if (DateTimeOffset.UtcNow - failedAt < NegativeCacheDuration)
                    {
                        return Task.FromResult<Uri>(null);
                    }
                    _failed.Remove(url);
                }

                if (_inflight.TryGetValue(url, out existing))
                {
                    return existing;
                }

                existing = ResolveCoreAsync(url, testUri);
                _inflight[url] = existing;
            }
            return existing;
        }

        private static async Task<Uri> ResolveCoreAsync(string url, Uri remoteUri)
        {
            try
            {
                var hash = HashKey(url);
                await EnsureDiskIndexAsync();

                string existingFile = null;
                lock (_sync)
                {
                    if (_diskIndex != null)
                    {
                        _diskIndex.TryGetValue(hash, out existingFile);
                    }
                }
                if (!string.IsNullOrEmpty(existingFile))
                {
                    var local = new Uri("ms-appdata:///local/icons/" + existingFile, UriKind.Absolute);
                    lock (_sync)
                    {
                        _mem[url] = local;
                    }
                    return local;
                }

                byte[] raw = await DownloadBytesAsync(remoteUri);
                if (raw == null || raw.Length < 16 || raw.Length > MaxIconBytes)
                {
                    MarkFailed(url);
                    return null;
                }

                var normalized = await NormalizeImagePayloadAsync(raw);
                if (normalized == null || normalized.Bytes == null || normalized.Bytes.Length < 16)
                {
                    MarkFailed(url);
                    return null;
                }

                var fileName = hash + normalized.Extension;
                var folder = await AppData.Folder.CreateFolderAsync("icons", CreationCollisionOption.OpenIfExists);
                var temp = await folder.CreateFileAsync(fileName + ".tmp", CreationCollisionOption.GenerateUniqueName);
                await FileIO.WriteBytesAsync(temp, normalized.Bytes);
                await temp.RenameAsync(fileName, NameCollisionOption.ReplaceExisting);

                var resultUri = new Uri("ms-appdata:///local/icons/" + fileName, UriKind.Absolute);
                lock (_sync)
                {
                    if (_diskIndex != null)
                    {
                        _diskIndex[hash] = fileName;
                    }
                    _mem[url] = resultUri;
                    _failed.Remove(url);
                }
                return resultUri;
            }
            catch
            {
                MarkFailed(url);
                return null;
            }
            finally
            {
                lock (_sync)
                {
                    _inflight.Remove(url);
                }
            }
        }

        private static void MarkFailed(string url)
        {
            lock (_sync)
            {
                _failed[url] = DateTimeOffset.UtcNow;
            }
        }

        private static async Task EnsureDiskIndexAsync()
        {
            lock (_sync)
            {
                if (_diskIndex != null)
                {
                    return;
                }
            }

            await _diskInitLock.WaitAsync();
            try
            {
                lock (_sync)
                {
                    if (_diskIndex != null)
                    {
                        return;
                    }
                }

                var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var folder = await AppData.Folder.CreateFolderAsync("icons", CreationCollisionOption.OpenIfExists);
                var files = await folder.GetFilesAsync();
                foreach (var f in files)
                {
                    if (f.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    int dot = f.Name.LastIndexOf('.');
                    if (dot > 0)
                    {
                        var stem = f.Name.Substring(0, dot);
                        index[stem] = f.Name;
                    }
                }

                lock (_sync)
                {
                    if (_diskIndex == null)
                    {
                        _diskIndex = index;
                    }
                }
            }
            finally
            {
                _diskInitLock.Release();
            }
        }

        private static void EnsureClients(out HttpClient primary, out HttpClient direct)
        {
            lock (_sync)
            {
                if (_proxyClient == null || _certVersion != ReadingPrefs.CertPolicyVersion)
                {
                    try
                    {
                        if (_directClient != null) _directClient.Dispose();
                        if (_directFilter != null) _directFilter.Dispose();
                        if (_proxyClient != null) _proxyClient.Dispose();
                        if (_proxyFilter != null) _proxyFilter.Dispose();
                    }
                    catch
                    {
                    }
                    _certVersion = ReadingPrefs.CertPolicyVersion;
                    _proxyFilter = HttpFactory.CreateFilter(true, true);
                    _proxyClient = HttpFactory.CreateClient(_proxyFilter);
                    _directFilter = HttpFactory.CreateFilter(false, true);
                    _directClient = HttpFactory.CreateClient(_directFilter);
                }
                primary = _proxyClient;
                direct = _directClient;
            }
        }

        private static async Task<byte[]> DownloadBytesAsync(Uri uri)
        {
            await _downloadLimit.WaitAsync();
            try
            {
                HttpClient primary;
                HttpClient direct;
                EnsureClients(out primary, out direct);

                byte[] bytes = await TryDownloadOnceAsync(primary, uri);
                if (bytes != null)
                {
                    return bytes;
                }
                return await TryDownloadOnceAsync(direct, uri);
            }
            finally
            {
                _downloadLimit.Release();
            }
        }

        private static async Task<byte[]> TryDownloadOnceAsync(HttpClient client, Uri uri)
        {
            try
            {
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(DownloadTimeoutSeconds)))
                using (var req = new HttpRequestMessage(HttpMethod.Get, uri))
                {
                    req.Headers.Accept.TryParseAdd("image/png,image/jpeg,image/gif,image/x-icon,image/*;q=0.8");
                    using (var resp = await client.SendRequestAsync(req).AsTask(cts.Token))
                    {
                        if (!resp.IsSuccessStatusCode)
                        {
                            return null;
                        }
                        var buf = await resp.Content.ReadAsBufferAsync().AsTask(cts.Token);
                        if (buf == null || buf.Length < 16 || buf.Length > MaxIconBytes)
                        {
                            return null;
                        }
                        return buf.ToArray();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        internal static async Task<NormalizedIcon> NormalizeImagePayloadAsync(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 16 || bytes.Length > MaxIconBytes)
            {
                return null;
            }

            if (IsPng(bytes))
            {
                return new NormalizedIcon { Extension = ".png", Bytes = bytes };
            }
            if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            {
                return new NormalizedIcon { Extension = ".jpg", Bytes = bytes };
            }
            if (bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x38)
            {
                return new NormalizedIcon { Extension = ".gif", Bytes = bytes };
            }
            if (bytes[0] == 0x42 && bytes[1] == 0x4D)
            {
                return new NormalizedIcon { Extension = ".bmp", Bytes = bytes };
            }

            // ICO: 00 00 01 00
            if (bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0x01 && bytes[3] == 0x00)
            {
                var embeddedPng = TryExtractLargestPngFromIco(bytes);
                if (embeddedPng != null)
                {
                    return new NormalizedIcon { Extension = ".png", Bytes = embeddedPng };
                }

                var transcoded = await TryTranscodeIcoToPngAsync(bytes);
                if (transcoded != null)
                {
                    return new NormalizedIcon { Extension = ".png", Bytes = transcoded };
                }

                return new NormalizedIcon { Extension = ".ico", Bytes = bytes };
            }

            return null;
        }

        private static bool IsPng(byte[] b)
        {
            return b.Length >= 8 &&
                   b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 &&
                   b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A;
        }

        private static byte[] TryExtractLargestPngFromIco(byte[] bytes)
        {
            if (bytes.Length < 6)
            {
                return null;
            }
            int count = bytes[4] | (bytes[5] << 8);
            if (count <= 0 || count > 64 || bytes.Length < 6 + count * 16)
            {
                return null;
            }

            byte[] best = null;
            int bestArea = -1;
            for (int i = 0; i < count; i++)
            {
                int entry = 6 + i * 16;
                int w = bytes[entry] == 0 ? 256 : bytes[entry];
                int h = bytes[entry + 1] == 0 ? 256 : bytes[entry + 1];
                uint size = (uint)(bytes[entry + 8] | (bytes[entry + 9] << 8) | (bytes[entry + 10] << 16) | (bytes[entry + 11] << 24));
                uint offset = (uint)(bytes[entry + 12] | (bytes[entry + 13] << 8) | (bytes[entry + 14] << 16) | (bytes[entry + 15] << 24));

                if (size < 8 || offset + (ulong)size > (ulong)bytes.Length)
                {
                    continue;
                }

                if (bytes[offset] == 0x89 && bytes[offset + 1] == 0x50 &&
                    bytes[offset + 2] == 0x4E && bytes[offset + 3] == 0x47 &&
                    bytes[offset + 4] == 0x0D && bytes[offset + 5] == 0x0A &&
                    bytes[offset + 6] == 0x1A && bytes[offset + 7] == 0x0A)
                {
                    int area = w * h;
                    if (area > bestArea)
                    {
                        bestArea = area;
                        best = new byte[size];
                        System.Buffer.BlockCopy(bytes, (int)offset, best, 0, (int)size);
                    }
                }
            }
            return best;
        }

        private static async Task<byte[]> TryTranscodeIcoToPngAsync(byte[] bytes)
        {
            try
            {
                using (var inStream = new InMemoryRandomAccessStream())
                {
                    await inStream.WriteAsync(bytes.AsBuffer());
                    inStream.Seek(0);

                    var decoder = await BitmapDecoder.CreateAsync(inStream);
                    uint frames = decoder.FrameCount;
                    if (frames == 0)
                    {
                        return null;
                    }

                    BitmapFrame bestFrame = null;
                    uint bestArea = 0;
                    for (uint i = 0; i < frames; i++)
                    {
                        var f = await decoder.GetFrameAsync(i);
                        uint area = f.PixelWidth * f.PixelHeight;
                        if (bestFrame == null || area > bestArea)
                        {
                            bestFrame = f;
                            bestArea = area;
                        }
                    }

                    if (bestFrame == null || bestFrame.PixelWidth == 0 || bestFrame.PixelHeight == 0)
                    {
                        return null;
                    }

                    var provider = await bestFrame.GetPixelDataAsync(
                        BitmapPixelFormat.Bgra8,
                        BitmapAlphaMode.Premultiplied,
                        new BitmapTransform(),
                        ExifOrientationMode.IgnoreExifOrientation,
                        ColorManagementMode.DoNotColorManage);
                    var pixels = provider.DetachPixelData();

                    using (var outStream = new InMemoryRandomAccessStream())
                    {
                        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, outStream);
                        encoder.SetPixelData(
                            BitmapPixelFormat.Bgra8,
                            BitmapAlphaMode.Premultiplied,
                            bestFrame.PixelWidth,
                            bestFrame.PixelHeight,
                            bestFrame.DpiX > 0 ? bestFrame.DpiX : 96.0,
                            bestFrame.DpiY > 0 ? bestFrame.DpiY : 96.0,
                            pixels);
                        await encoder.FlushAsync();

                        var outBytes = new byte[(int)outStream.Size];
                        outStream.Seek(0);
                        await outStream.ReadAsync(outBytes.AsBuffer(), (uint)outBytes.Length, InputStreamOptions.None);
                        return outBytes;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        public static bool IsUnsupportedExtension(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            return path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ||
                   path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase);
        }

        private static string HashKey(string url)
        {
            var sha = HashAlgorithmProvider.OpenAlgorithm("SHA256");
            var data = CryptographicBuffer.ConvertStringToBinary(url, BinaryStringEncoding.Utf8);
            var hex = CryptographicBuffer.EncodeToHexString(sha.HashData(data));
            return hex.Length > 32 ? hex.Substring(0, 32) : hex;
        }

        public static async Task ClearAsync()
        {
            lock (_sync)
            {
                _mem.Clear();
                _failed.Clear();
                _diskIndex = null;
            }
            try
            {
                var folder = await AppData.Folder.GetFolderAsync("icons");
                await folder.DeleteAsync();
            }
            catch
            {
            }
        }
    }
}
