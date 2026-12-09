using System;
using DiscuzAssistant.Helpers;
using Windows.Data.Json;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace DiscuzAssistant.Services
{
    /// <summary>
    /// 登录 Cookie 持久化。
    /// Windows.Web.Http 的 HttpBaseProtocolFilter 把 Cookie 存放在应用容器里，
    /// 这里再把它们镜像备份到 LocalSettings，应用启动时显式恢复，
    /// 确保 auth/saltkey 等登录凭证重启后依然生效（登录状态持久化）。
    /// </summary>
    public static class CookieVault
    {
        private const string KeyPrefix = "cookies_";

        public static void Save(HttpBaseProtocolFilter filter, string host)
        {
            try
            {
                var uri = new Uri("http://" + host + "/");
                var cookies = filter.CookieManager.GetCookies(uri);
                var arr = new JsonArray();
                foreach (HttpCookie c in cookies)
                {
                    var o = new JsonObject();
                    o["name"] = JsonValue.CreateStringValue(c.Name);
                    o["value"] = JsonValue.CreateStringValue(c.Value);
                    o["domain"] = JsonValue.CreateStringValue(c.Domain);
                    o["path"] = JsonValue.CreateStringValue(c.Path);
                    o["secure"] = JsonValue.CreateBooleanValue(c.Secure);
                    o["httpOnly"] = JsonValue.CreateBooleanValue(c.HttpOnly);
                    arr.Add(o);
                }
                AppData.Settings.Values[KeyPrefix + host] = arr.Stringify();
            }
            catch
            {
                // 备份失败不影响本次会话
            }
        }

        public static void Restore(HttpBaseProtocolFilter filter, string host)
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
                    filter.CookieManager.SetCookie(c, false);
                }
            }
            catch
            {
                // 恢复失败则当未登录处理
            }
        }

        public static void Clear(string host)
        {
            AppData.Settings.Values.Remove(KeyPrefix + host);
        }
    }
}
