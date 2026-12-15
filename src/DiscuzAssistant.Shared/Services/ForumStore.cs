using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using Windows.Data.Json;

namespace DiscuzAssistant.Services
{
    /// <summary>
    /// 论坛站点列表持久化（forums.json）。
    /// </summary>
    public static class ForumStore
    {
        private const string FileName = "forums.json";

        /// <summary>首次启动预置的站点，可随时在管理页删除。</summary>
        public static readonly ForumSite[] SeedSites =
        {
            new ForumSite { Name = "Discourse Meta", BaseUrl = "https://meta.discourse.org", Engine = ForumEngine.Discourse, IsBuiltIn = true },
            new ForumSite { Name = "其乐社区", BaseUrl = "https://keylol.com", IsBuiltIn = true }
        };

        public static string NormalizeUrl(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return null;
            }
            var url = input.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (url.Contains("://")) return null;
                url = "https://" + url;
            }
            url = url.TrimEnd('/');
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https") ||
                string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            {
                return null;
            }
            return uri.AbsoluteUri.TrimEnd('/');
        }

        public static string KeyFor(string baseUrl)
        {
            var sha = global::Windows.Security.Cryptography.Core.HashAlgorithmProvider.OpenAlgorithm("SHA256");
            var data = global::Windows.Security.Cryptography.CryptographicBuffer.ConvertStringToBinary(
                baseUrl, global::Windows.Security.Cryptography.BinaryStringEncoding.Utf8);
            return global::Windows.Security.Cryptography.CryptographicBuffer.EncodeToHexString(sha.HashData(data));
        }

        public static async Task<List<ForumSite>> LoadAsync()
        {
            var raw = await AppData.ReadTextAsync(FileName);
            if (raw == null)
            {
                return InitialSites();
            }

            var sites = new List<ForumSite>();
            try
            {
                var arr = JsonArray.Parse(raw);
                foreach (var o in arr.Items())
                {
                    var baseUrl = NormalizeUrl(o.Str("baseUrl"));
                    if (string.IsNullOrEmpty(baseUrl))
                    {
                        continue;
                    }
                    sites.Add(new ForumSite
                    {
                        Id = o.Str("id", baseUrl),
                        Name = o.Str("name"),
                        IconUrl = string.IsNullOrEmpty(o.Str("iconUrl")) ? null : o.Str("iconUrl"),
                        BaseUrl = baseUrl,
                        Engine = o.Str("engine") == "discourse" ? ForumEngine.Discourse : ForumEngine.Discuz,
                        ColorIndex = Math.Max(0, o.Int("colorIndex")),
                        IsBuiltIn = o.Bool("isBuiltIn"),
                        AddedAt = o.Str("addedAt").FromUnix()
                    });
                }
            }
            catch
            {
                // 数据损坏时回到预置列表
                return InitialSites();
            }
            return sites;
        }

        private static List<ForumSite> InitialSites()
        {
            return SeedSites.Select((s, i) => new ForumSite {
                Id = NormalizeUrl(s.BaseUrl), BaseUrl = s.BaseUrl, Name = s.Name, Engine = s.Engine,
                ColorIndex = i, IsBuiltIn = true, AddedAt = DateTime.Now
            }).ToList();
        }

        public static async Task SaveAsync(IEnumerable<ForumSite> sites)
        {
            var arr = new JsonArray();
            foreach (var s in sites)
            {
                var o = new JsonObject();
                o["id"] = JsonValue.CreateStringValue(s.Id ?? s.BaseUrl);
                o["engine"] = JsonValue.CreateStringValue(s.Engine == ForumEngine.Discourse ? "discourse" : "discuz");
                o["name"] = JsonValue.CreateStringValue(s.Name ?? "");
                if (!string.IsNullOrEmpty(s.IconUrl))
                {
                    o["iconUrl"] = JsonValue.CreateStringValue(s.IconUrl);
                }
                o["baseUrl"] = JsonValue.CreateStringValue(s.BaseUrl ?? "");
                o["colorIndex"] = JsonValue.CreateNumberValue(s.ColorIndex);
                o["isBuiltIn"] = JsonValue.CreateBooleanValue(s.IsBuiltIn);
                o["addedAt"] = JsonValue.CreateStringValue(
                    ((long)(s.AddedAt.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalSeconds).ToString());
                arr.Add(o);
            }
            await AppData.ReplaceTextAsync(FileName, arr.Stringify());
        }
    }
}
