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

        /// <summary>首次启动预置的站点（都是常见 Discuz! 站点，可随时在管理页删除）。</summary>
        public static readonly ForumSite[] SeedSites =
        {
            new ForumSite { Name = "远景论坛", BaseUrl = "http://bbs.pcbeta.com", IsBuiltIn = true },
            new ForumSite { Name = "卡饭论坛", BaseUrl = "http://bbs.kafan.cn", IsBuiltIn = true },
            new ForumSite { Name = "无忧启动", BaseUrl = "http://bbs.wuyou.net", IsBuiltIn = true },
            new ForumSite { Name = "恩山无线论坛", BaseUrl = "http://www.right.com.cn/forum", IsBuiltIn = true }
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
                url = "http://" + url;
            }
            url = url.TrimEnd('/');
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https") ||
                string.IsNullOrEmpty(uri.Host))
            {
                return null;
            }
            return url;
        }

        public static async Task<List<ForumSite>> LoadAsync()
        {
            var raw = await AppData.ReadTextAsync(FileName);
            if (raw == null)
            {
                return SeedSites.Select((s, i) =>
                {
                    s.Id = NormalizeUrl(s.BaseUrl);
                    s.ColorIndex = i % 8;
                    s.AddedAt = DateTime.Now;
                    return s;
                }).ToList();
            }

            var sites = new List<ForumSite>();
            try
            {
                var arr = JsonArray.Parse(raw);
                foreach (var o in arr.Items())
                {
                    var baseUrl = o.Str("baseUrl");
                    if (string.IsNullOrEmpty(baseUrl))
                    {
                        continue;
                    }
                    sites.Add(new ForumSite
                    {
                        Id = o.Str("id", baseUrl),
                        Name = o.Str("name"),
                        BaseUrl = baseUrl,
                        ColorIndex = o.Int("colorIndex"),
                        IsBuiltIn = o.Bool("isBuiltIn"),
                        AddedAt = o.Str("addedAt").FromUnix()
                    });
                }
            }
            catch
            {
                // 数据损坏时回到预置列表
                return SeedSites.ToList();
            }
            return sites;
        }

        public static Task SaveAsync(IEnumerable<ForumSite> sites)
        {
            var arr = new JsonArray();
            foreach (var s in sites)
            {
                var o = new JsonObject();
                o["id"] = JsonValue.CreateStringValue(s.Id ?? s.BaseUrl);
                o["name"] = JsonValue.CreateStringValue(s.Name ?? "");
                o["baseUrl"] = JsonValue.CreateStringValue(s.BaseUrl ?? "");
                o["colorIndex"] = JsonValue.CreateNumberValue(s.ColorIndex);
                o["isBuiltIn"] = JsonValue.CreateBooleanValue(s.IsBuiltIn);
                o["addedAt"] = JsonValue.CreateStringValue(
                    ((long)(s.AddedAt.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalSeconds).ToString());
                arr.Add(o);
            }
            return AppData.WriteTextAsync(FileName, arr.Stringify());
        }
    }
}
