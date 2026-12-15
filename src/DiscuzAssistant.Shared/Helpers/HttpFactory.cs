using System;
using System.Globalization;
using System.Threading.Tasks;
using DiscuzAssistant.Services;
using Windows.Security.Cryptography.Certificates;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 统一构造网络请求过滤器、客户端（含可选旧系统证书兼容）以及可读网络错误诊断包装。
    /// </summary>
    internal static class HttpFactory
    {
        public static HttpBaseProtocolFilter CreateFilter(bool useProxy, bool allowAutoRedirect)
        {
            var filter = new HttpBaseProtocolFilter();
            try { filter.UseProxy = useProxy; }
            catch { }
            try { filter.AllowAutoRedirect = allowAutoRedirect; }
            catch { }
            try { filter.AutomaticDecompression = true; }
            catch { }
            try { filter.CacheControl.ReadBehavior = HttpCacheReadBehavior.MostRecent; }
            catch { }

            if (ReadingPrefs.AllowLegacyCertFallback)
            {
                try
                {
                    filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Untrusted);
                    filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.IncompleteChain);
                    filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Expired);
                }
                catch
                {
                }
            }
            return filter;
        }

        public static HttpClient CreateClient(IHttpFilter filter)
        {
            var client = new HttpClient(filter);
            try
            {
                var major = global::Windows.ApplicationModel.Package.Current.Id.Version.Major;
                client.DefaultRequestHeaders.UserAgent.TryParseAdd(
                    "DiscuzAssistant/" + major.ToString(CultureInfo.InvariantCulture));
            }
            catch
            {
                // 测试宿主或受限环境允许跳过包版本号读取
            }
            return client;
        }

        public static Exception WrapNetworkError(Exception ex, Uri uri)
        {
            if (ex == null)
            {
                return new DiscuzApiException("网络请求失败。");
            }
            if (ex is DiscuzApiException || ex is InvalidOperationException)
            {
                return ex;
            }

            uint hr = (uint)ex.HResult;
            if (ex.InnerException != null)
            {
                uint innerHr = (uint)ex.InnerException.HResult;
                if (hr == 0 || (innerHr >= 0x80072EE0 && innerHr <= 0x800BFFFF))
                {
                    hr = innerHr;
                }
            }

            if (ex is TaskCanceledException || ex is OperationCanceledException || hr == 0x80072EE2)
            {
                return new DiscuzApiException("网络请求超时，请检查网络连接或稍后重试。");
            }

            string host = uri != null ? uri.Host : "";
            switch (hr)
            {
                case 0x80072EE7:
                    return new DiscuzApiException(string.Format(
                        CultureInfo.InvariantCulture,
                        "无法解析服务器域名（{0}），请检查手机 Wi-Fi/蜂窝网络、DNS 或代理设置 [0x80072EE7]",
                        host));

                case 0x80072EFD:
                    return new DiscuzApiException(string.Format(
                        CultureInfo.InvariantCulture,
                        "无法连接到服务器（{0}），请检查网络或代理设置 [0x80072EFD]",
                        host));

                case 0x80072EFE:
                case 0x80072EFF:
                    return new DiscuzApiException(string.Format(
                        CultureInfo.InvariantCulture,
                        "与服务器（{0}）的连接被中断，请稍后重试 [0x{1:X8}]",
                        host, hr));

                case 0x800B0109:
                case 0x800B0101:
                case 0x80072F0D:
                case 0x80072F05:
                case 0x80072F06:
                case 0x80072F8F:
                    return new DiscuzApiException(string.Format(
                        CultureInfo.InvariantCulture,
                        "HTTPS 证书校验失败（{0}）。旧版系统可能缺少新根证书或日期时间不准确；可在「设置与关于」开启「兼容旧系统 HTTPS 证书」后重试 [0x{1:X8}]",
                        host, hr));

                default:
                    var msg = string.IsNullOrWhiteSpace(ex.Message) ? "网络请求失败" : ex.Message.Trim();
                    return new DiscuzApiException(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} [0x{1:X8}]",
                        msg, hr));
            }
        }
    }
}
