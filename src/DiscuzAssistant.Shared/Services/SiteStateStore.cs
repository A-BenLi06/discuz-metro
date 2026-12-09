using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using Windows.Data.Json;

namespace DiscuzAssistant.Services
{
    /// <summary>
    /// 各站点登录快照持久化（LocalSettings）。
    /// </summary>
    public static class SiteStateStore
    {
        private const string KeyPrefix = "sitestate_";

        public static void Save(string host, UserProfile profile, string formHash)
        {
            var o = new JsonObject();
            o["host"] = JsonValue.CreateStringValue(host ?? "");
            o["uid"] = JsonValue.CreateStringValue(profile != null ? profile.Uid : "");
            o["username"] = JsonValue.CreateStringValue(profile != null ? profile.Username : "");
            o["avatar"] = JsonValue.CreateStringValue(profile != null ? (profile.Avatar ?? "") : "");
            o["formhash"] = JsonValue.CreateStringValue(formHash ?? "");
            o["loggedIn"] = JsonValue.CreateBooleanValue(profile != null && !string.IsNullOrEmpty(profile.Uid) && profile.Uid != "0");
            AppData.Settings.Values[KeyPrefix + host] = o.Stringify();
        }

        public static SiteState Load(string host)
        {
            try
            {
                var raw = AppData.Settings.Values[KeyPrefix + host] as string;
                if (string.IsNullOrEmpty(raw))
                {
                    return null;
                }
                var o = JsonObject.Parse(raw);
                return new SiteState
                {
                    Host = o.Str("host", host),
                    Uid = o.Str("uid"),
                    Username = o.Str("username"),
                    Avatar = o.Str("avatar"),
                    FormHash = o.Str("formhash"),
                    LoggedIn = o.Bool("loggedIn")
                };
            }
            catch
            {
                return null;
            }
        }

        public static void Clear(string host)
        {
            AppData.Settings.Values.Remove(KeyPrefix + host);
        }
    }
}
