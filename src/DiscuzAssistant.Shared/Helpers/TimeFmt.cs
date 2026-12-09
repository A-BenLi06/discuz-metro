using System;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// Unix 时间戳解析与相对时间展示。
    /// </summary>
    public static class TimeFmt
    {
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static DateTime FromUnix(this string ts)
        {
            long v;
            if (!long.TryParse(ts, out v) || v <= 0)
            {
                return DateTime.MinValue;
            }
            if (v > 100000000000L)
            {
                // 毫秒时间戳
                return Epoch.AddMilliseconds(v).ToLocalTime();
            }
            return Epoch.AddSeconds(v).ToLocalTime();
        }

        public static string Relative(DateTime time)
        {
            if (time == DateTime.MinValue)
            {
                return "";
            }
            var span = DateTime.Now - time;
            if (span.TotalMinutes < 1)
            {
                return "刚刚";
            }
            if (span.TotalMinutes < 60)
            {
                return string.Format("{0}分钟前", (int)span.TotalMinutes);
            }
            if (span.TotalHours < 24)
            {
                return string.Format("{0}小时前", (int)span.TotalHours);
            }
            if (span.TotalDays < 30)
            {
                return string.Format("{0}天前", (int)span.TotalDays);
            }
            return time.ToString("yyyy-MM-dd");
        }

        public static string Short(DateTime time)
        {
            if (time == DateTime.MinValue)
            {
                return "";
            }
            if (time.Year == DateTime.Now.Year)
            {
                return time.ToString("MM-dd HH:mm");
            }
            return time.ToString("yyyy-MM-dd");
        }
    }
}
