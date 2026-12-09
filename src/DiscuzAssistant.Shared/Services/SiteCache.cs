using System;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using Windows.Data.Json;

namespace DiscuzAssistant.Services
{
    /// <summary>
    /// 论坛首页数据的磁盘缓存：下次启动秒开首页（加载更迅速），TTL 内不重新请求。
    /// </summary>
    public static class SiteCache
    {
        private const int TtlMinutes = 30;

        private static string FileName(string host)
        {
            return "fi_" + host + ".json";
        }

        public static Task CacheForumIndexAsync(string host, JsonObject variables)
        {
            var o = new JsonObject();
            o["ts"] = JsonValue.CreateNumberValue(DateTime.UtcNow.Ticks);
            o["vars"] = variables;
            return AppData.WriteTextAsync(FileName(host), o.Stringify());
        }

        /// <summary>读取缓存；stale=true 时即使过期也返回（离线兜底）。</summary>
        public static async Task<JsonObject> LoadForumIndexAsync(string host, bool allowStale = false)
        {
            var raw = await AppData.ReadTextAsync(FileName(host));
            if (raw == null)
            {
                return null;
            }
            try
            {
                var o = JsonObject.Parse(raw);
                IJsonValue tsVal;
                if (!o.TryGetValue("ts", out tsVal) || tsVal.ValueType != JsonValueType.Number)
                {
                    return null;
                }
                var ts = (long)tsVal.GetNumber();
                var age = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - ts);
                if (!allowStale && age > TimeSpan.FromMinutes(TtlMinutes))
                {
                    return null;
                }
                IJsonValue varsVal;
                if (!o.TryGetValue("vars", out varsVal) || varsVal.ValueType != JsonValueType.Object)
                {
                    return null;
                }
                return varsVal.GetObject();
            }
            catch
            {
                return null;
            }
        }

        public static Task ClearAsync(string host)
        {
            return AppData.DeleteFileAsync(FileName(host));
        }
    }
}
