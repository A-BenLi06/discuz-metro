using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DiscuzAssistant.Models;
using HtmlAgilityPack;
using Windows.Data.Json;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 异步发现站点自身的官方图标（Discourse manifest / HTML link / favicon.ico），并触发本地缓存。
    /// 任何探测异常均静默回退，绝不阻塞页面加载。
    /// </summary>
    internal static class SiteIconResolver
    {
        private sealed class CandidateItem
        {
            public string Url;
            public int Score;
        }

        private const int FetchTimeoutSeconds = 8;
        private static readonly object _sync = new object();
        private static int _certVersion = -1;
        private static HttpBaseProtocolFilter _proxyFilter;
        private static HttpClient _proxyClient;
        private static HttpBaseProtocolFilter _directFilter;
        private static HttpClient _directClient;

        public static async Task<string> DiscoverAsync(ForumSite site)
        {
            if (site == null || string.IsNullOrWhiteSpace(site.BaseUrl))
            {
                return null;
            }

            Uri baseUri;
            if (!Uri.TryCreate(site.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out baseUri))
            {
                return null;
            }
            if ((baseUri.Scheme != "http" && baseUri.Scheme != "https") ||
                baseUri.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var candidates = new List<string>();
            try
            {
                if (site.Engine == ForumEngine.Discourse)
                {
                    var manifestText = await FetchTextAsync(new Uri(baseUri, "manifest.webmanifest"));
                    if (!string.IsNullOrEmpty(manifestText))
                    {
                        AddRangeUnique(candidates, ExtractManifestCandidates(manifestText, baseUri));
                    }
                    if (candidates.Count == 0)
                    {
                        var html = await FetchTextAsync(baseUri);
                        if (!string.IsNullOrEmpty(html))
                        {
                            AddRangeUnique(candidates, ExtractHtmlIconCandidates(html, baseUri));
                        }
                    }
                }
                else
                {
                    var html = await FetchTextAsync(baseUri);
                    if (string.IsNullOrEmpty(html))
                    {
                        html = await FetchTextAsync(new Uri(baseUri, "forum.php"));
                    }
                    if (!string.IsNullOrEmpty(html))
                    {
                        AddRangeUnique(candidates, ExtractHtmlIconCandidates(html, baseUri));
                    }
                }
            }
            catch
            {
            }

            Uri favSub;
            if (Uri.TryCreate(baseUri, "favicon.ico", out favSub))
            {
                AddUnique(candidates, favSub.AbsoluteUri);
            }
            Uri favRoot;
            if (Uri.TryCreate(baseUri, "/favicon.ico", out favRoot))
            {
                AddUnique(candidates, favRoot.AbsoluteUri);
            }

            foreach (var candidate in candidates)
            {
                var localUri = await IconCache.ResolveAsync(candidate);
                if (localUri != null)
                {
                    return candidate;
                }
            }
            return null;
        }

        internal static List<string> ExtractManifestCandidates(string jsonText, Uri baseUri)
        {
            var items = new List<CandidateItem>();
            JsonObject root;
            if (string.IsNullOrWhiteSpace(jsonText) || !JsonObject.TryParse(jsonText, out root))
            {
                return new List<string>();
            }
            foreach (var o in root.Arr("icons").Items())
            {
                var src = ResolveUrl(o.Str("src"), baseUri);
                if (src == null)
                {
                    continue;
                }
                var purpose = o.Str("purpose");
                if (purpose.IndexOf("monochrome", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                var type = o.Str("type");
                if (type.IndexOf("svg", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("webp", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                int size = ParseMaxSize(o.Str("sizes"));
                int score = type.IndexOf("png", StringComparison.OrdinalIgnoreCase) >= 0 ? 1000 : 800;
                if (size >= 64 && size <= 192)
                {
                    score += 300 - Math.Abs(144 - size);
                }
                else if (size > 192)
                {
                    score += Math.Max(0, 200 - (size - 192) / 4);
                }
                else if (size > 0)
                {
                    score += size;
                }
                items.Add(new CandidateItem { Url = src, Score = score });
            }
            return items.OrderByDescending(i => i.Score).Select(i => i.Url).Distinct(StringComparer.Ordinal).ToList();
        }

        internal static List<string> ExtractHtmlIconCandidates(string html, Uri baseUri)
        {
            if (string.IsNullOrWhiteSpace(html) || baseUri == null)
            {
                return new List<string>();
            }

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var items = new List<CandidateItem>();
            foreach (var link in doc.DocumentNode.Descendants("link"))
            {
                var rel = (WebUtility.HtmlDecode(link.GetAttributeValue("rel", "")) ?? "").Trim();
                if (rel.Length == 0)
                {
                    continue;
                }

                var lowerRel = rel.ToLowerInvariant();
                if (lowerRel.Contains("mask-icon") || lowerRel.Contains("fluid-icon") ||
                    lowerRel.Contains("stylesheet") || lowerRel.Contains("alternate") ||
                    lowerRel.Contains("canonical") || lowerRel.Contains("manifest"))
                {
                    continue;
                }
                if (!lowerRel.Contains("icon"))
                {
                    continue;
                }

                var href = ResolveUrl(link.GetAttributeValue("href", ""), baseUri);
                if (href == null)
                {
                    continue;
                }

                var type = (link.GetAttributeValue("type", "") ?? "").ToLowerInvariant();
                if (type.Contains("svg") || type.Contains("webp"))
                {
                    continue;
                }

                int score = 0;
                if (lowerRel.Contains("apple-touch-icon"))
                {
                    score += 2000;
                }
                else if (lowerRel == "icon" || lowerRel == "shortcut icon" || lowerRel == "icon shortcut")
                {
                    score += 1000;
                }
                else
                {
                    score += 500;
                }

                if (href.IndexOf(".png", StringComparison.OrdinalIgnoreCase) >= 0 || type.Contains("png"))
                {
                    score += 300;
                }
                else if (href.IndexOf(".ico", StringComparison.OrdinalIgnoreCase) >= 0 || type.Contains("icon"))
                {
                    score += 100;
                }

                int size = ParseMaxSize(link.GetAttributeValue("sizes", ""));
                if (size >= 48 && size <= 192)
                {
                    score += 250 - Math.Abs(128 - size);
                }
                else if (size > 192)
                {
                    score += 150;
                }
                else if (size > 0)
                {
                    score += size;
                }

                items.Add(new CandidateItem { Url = href, Score = score });
            }

            return items.OrderByDescending(i => i.Score).Select(i => i.Url).Distinct(StringComparer.Ordinal).ToList();
        }

        private static string ResolveUrl(string raw, Uri baseUri)
        {
            if (string.IsNullOrWhiteSpace(raw) || baseUri == null)
            {
                return null;
            }
            var trimmed = WebUtility.HtmlDecode(raw).Trim();
            if (trimmed.Length == 0 ||
                trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
            if (trimmed.StartsWith("//"))
            {
                trimmed = baseUri.Scheme + ":" + trimmed;
            }
            Uri uri;
            if (!Uri.TryCreate(baseUri, trimmed, out uri))
            {
                return null;
            }
            if ((uri.Scheme != "http" && uri.Scheme != "https") || IconCache.IsUnsupportedExtension(uri.AbsolutePath))
            {
                return null;
            }
            return uri.AbsoluteUri;
        }

        private static int ParseMaxSize(string sizes)
        {
            if (string.IsNullOrWhiteSpace(sizes))
            {
                return 0;
            }
            int max = 0;
            var matches = Regex.Matches(sizes, @"(\d+)\s*[xX]\s*(\d+)");
            foreach (Match m in matches)
            {
                int w;
                if (int.TryParse(m.Groups[1].Value, out w) && w > max)
                {
                    max = w;
                }
            }
            return max;
        }

        private static void AddRangeUnique(List<string> target, IEnumerable<string> source)
        {
            if (source == null) return;
            foreach (var item in source) AddUnique(target, item);
        }

        private static void AddUnique(List<string> target, string url)
        {
            if (!string.IsNullOrEmpty(url) && !target.Contains(url, StringComparer.Ordinal))
            {
                target.Add(url);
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

        private static async Task<string> FetchTextAsync(Uri uri)
        {
            HttpClient primary;
            HttpClient direct;
            EnsureClients(out primary, out direct);

            string text = await TryFetchOnceAsync(primary, uri);
            if (text != null)
            {
                return text;
            }
            return await TryFetchOnceAsync(direct, uri);
        }

        private static async Task<string> TryFetchOnceAsync(HttpClient client, Uri uri)
        {
            try
            {
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(FetchTimeoutSeconds)))
                using (var req = new HttpRequestMessage(HttpMethod.Get, uri))
                {
                    using (var resp = await client.SendRequestAsync(req).AsTask(cts.Token))
                    {
                        if (!resp.IsSuccessStatusCode)
                        {
                            return null;
                        }
                        return await resp.Content.ReadAsStringAsync().AsTask(cts.Token);
                    }
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
