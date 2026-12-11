using Windows.Data.Json;
using Windows.Storage;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 帖子阅读页码记忆（本地最多保留最近 80 篇多页主题的阅读进度）。
    /// </summary>
    internal static class ReadingHistory
    {
        private const string SettingsKey = "ReadingPages";
        private const int MaxEntries = 80;

        public static int GetPage(string host, string tid)
        {
            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(tid)) return 1;
            var key = host + "|" + tid;
            try
            {
                var arr = ReadArray();
                for (int i = 0; i < arr.Count; i++)
                {
                    var obj = arr[i].GetObject();
                    if (obj.Str("k") == key)
                    {
                        int p = obj.Int("p", 1);
                        return p > 1 ? p : 1;
                    }
                }
            }
            catch
            {
            }
            return 1;
        }

        public static void SavePage(string host, string tid, int page)
        {
            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(tid)) return;
            var key = host + "|" + tid;
            try
            {
                var arr = ReadArray();
                for (int i = arr.Count - 1; i >= 0; i--)
                {
                    if (arr[i].GetObject().Str("k") == key)
                    {
                        arr.RemoveAt(i);
                    }
                }
                if (page > 1)
                {
                    var obj = new JsonObject();
                    obj["k"] = JsonValue.CreateStringValue(key);
                    obj["p"] = JsonValue.CreateNumberValue(page);
                    arr.Insert(0, obj);
                }
                while (arr.Count > MaxEntries)
                {
                    arr.RemoveAt(arr.Count - 1);
                }
                ApplicationData.Current.LocalSettings.Values[SettingsKey] = arr.Stringify();
            }
            catch
            {
            }
        }

        public static void Clear()
        {
            try
            {
                ApplicationData.Current.LocalSettings.Values.Remove(SettingsKey);
            }
            catch
            {
            }
        }

        private static JsonArray ReadArray()
        {
            var settings = ApplicationData.Current.LocalSettings;
            object raw;
            if (settings != null && settings.Values.TryGetValue(SettingsKey, out raw))
            {
                var text = raw as string;
                if (!string.IsNullOrEmpty(text))
                {
                    return JsonArray.Parse(text);
                }
            }
            return new JsonArray();
        }
    }
}
