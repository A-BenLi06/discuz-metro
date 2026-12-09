using System;
using DiscuzAssistant.Helpers;
using Windows.Data.Json;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace DiscuzAssistant.Services
{
    /// <summary>
    /// 将旧版保存的 Cookie 一次性迁回系统容器。
    /// </summary>
    public static class CookieVault
    {
        private const string KeyPrefix = "cookies_";

        public static void Migrate(HttpBaseProtocolFilter filter, string host)
        {
            try
            {
                var raw = AppData.Settings.Values[KeyPrefix + host] as string;
                if (string.IsNullOrEmpty(raw))
                {
                    return;
                }
                var arr = JsonArray.Parse(raw);
                foreach (IJsonValue v in arr)
                {
                    if (v.ValueType != JsonValueType.Object)
                    {
                        continue;
                    }
                    var o = v.GetObject();
                    var c = new HttpCookie(o.Str("name"), o.Str("domain"), o.Str("path"));
                    c.Value = o.Str("value");
                    c.Secure = o.Bool("secure");
                    c.HttpOnly = o.Bool("httpOnly");
                    var domain = c.Domain.TrimStart('.');
                    if (host.Equals(domain, StringComparison.OrdinalIgnoreCase)) filter.CookieManager.SetCookie(c, false);
                }
            }
            catch
            {
                // 旧数据不可用时使用系统 Cookie 容器。
            }
            finally { Clear(host); }
        }

        public static void Clear(string host)
        {
            AppData.Settings.Values.Remove(KeyPrefix + host);
        }
    }
}
