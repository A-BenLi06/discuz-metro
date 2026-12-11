using System.Globalization;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 论坛大数字紧凑格式化。
    /// </summary>
    public static class NumFmt
    {
        public static string Compact(int n)
        {
            if (n < 0)
            {
                return "0";
            }
            if (n < 10000)
            {
                return n.ToString("N0", CultureInfo.InvariantCulture);
            }
            return string.Format(CultureInfo.InvariantCulture, "{0:0.#}万", n / 10000.0);
        }
    }
}
