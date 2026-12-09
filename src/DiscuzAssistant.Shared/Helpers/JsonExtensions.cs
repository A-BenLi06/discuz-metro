using System;
using System.Collections.Generic;
using System.Globalization;
using Windows.Data.Json;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// JsonObject / JsonArray 的容错取值扩展（Discuz 不同版本返回结构略有差异）。
    /// </summary>
    public static class JsonExtensions
    {
        public static string Str(this JsonObject obj, string key, string fallback = "")
        {
            if (obj == null || string.IsNullOrEmpty(key))
            {
                return fallback;
            }
            IJsonValue v;
            if (!obj.TryGetValue(key, out v))
            {
                return fallback;
            }
            switch (v.ValueType)
            {
                case JsonValueType.String:
                    return v.GetString();
                case JsonValueType.Number:
                    return v.GetNumber().ToString(CultureInfo.InvariantCulture);
                case JsonValueType.Boolean:
                    return v.GetBoolean() ? "1" : "0";
                default:
                    return fallback;
            }
        }

        public static int Int(this JsonObject obj, string key, int fallback = 0)
        {
            string s = obj.Str(key, null);
            if (s == null)
            {
                return fallback;
            }
            int i;
            if (int.TryParse(s.Trim(), out i))
            {
                return i;
            }
            double d;
            if (double.TryParse(s.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out d))
            {
                return (int)d;
            }
            return fallback;
        }

        public static bool Bool(this JsonObject obj, string key, bool fallback = false)
        {
            string s = obj.Str(key, null);
            if (s == null)
            {
                return fallback;
            }
            if (s == "1" || s == "true" || s == "True")
            {
                return true;
            }
            if (s == "0" || s == "false" || s == "False")
            {
                return false;
            }
            return fallback;
        }

        public static JsonObject Obj(this JsonObject obj, string key)
        {
            if (obj == null)
            {
                return null;
            }
            IJsonValue v;
            if (!obj.TryGetValue(key, out v))
            {
                return null;
            }
            return v.ValueType == JsonValueType.Object ? v.GetObject() : null;
        }

        public static JsonArray Arr(this JsonObject obj, string key)
        {
            if (obj == null)
            {
                return null;
            }
            IJsonValue v;
            if (!obj.TryGetValue(key, out v))
            {
                return null;
            }
            return v.ValueType == JsonValueType.Array ? v.GetArray() : null;
        }

        /// <summary>取出数组里的全部对象元素。</summary>
        public static List<JsonObject> Items(this JsonArray arr)
        {
            var list = new List<JsonObject>();
            if (arr == null)
            {
                return list;
            }
            foreach (IJsonValue v in arr)
            {
                if (v.ValueType == JsonValueType.Object)
                {
                    list.Add(v.GetObject());
                }
            }
            return list;
        }
    }
}
