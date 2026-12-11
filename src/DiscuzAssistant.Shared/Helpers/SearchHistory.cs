using System;
using System.Collections.Generic;
using Windows.Data.Json;
using Windows.Storage;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 全站搜索最近关键词历史（本地保留最近 10 条）。
    /// </summary>
    internal static class SearchHistory
    {
        private const string SettingsKey = "SearchHistory";
        private const int MaxEntries = 10;

        public static IList<string> Load()
        {
            var result = new List<string>();
            try
            {
                var arr = ReadArray();
                for (int i = 0; i < arr.Count; i++)
                {
                    if (arr[i].ValueType == JsonValueType.String)
                    {
                        var val = arr[i].GetString();
                        if (!string.IsNullOrWhiteSpace(val)) result.Add(val);
                    }
                }
            }
            catch
            {
            }
            return result;
        }

        public static void Add(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return;
            var trimmed = query.Trim();
            try
            {
                var arr = ReadArray();
                for (int i = arr.Count - 1; i >= 0; i--)
                {
                    if (arr[i].ValueType == JsonValueType.String &&
                        string.Equals(arr[i].GetString(), trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        arr.RemoveAt(i);
                    }
                }
                arr.Insert(0, JsonValue.CreateStringValue(trimmed));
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
