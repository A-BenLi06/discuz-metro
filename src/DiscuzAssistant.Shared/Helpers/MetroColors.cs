using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 统一获取当前平台 Metro 语义画刷（Windows 8.1 为官方 #0072C6 蓝阶，WP 8.1 自动跟随系统强调色）。
    /// </summary>
    internal static class MetroColors
    {
        private static readonly SolidColorBrush FallbackAccent = new SolidColorBrush(Color.FromArgb(255, 0x00, 0x72, 0xC6));
        private static readonly SolidColorBrush FallbackAccentDark = new SolidColorBrush(Color.FromArgb(255, 0x00, 0x5A, 0x9E));
        private static readonly SolidColorBrush FallbackAccentLink = new SolidColorBrush(Color.FromArgb(255, 0x4D, 0xA6, 0xFF));
        private static readonly SolidColorBrush FallbackNeutralTile = new SolidColorBrush(Color.FromArgb(255, 0x2B, 0x2B, 0x2B));
        private static readonly SolidColorBrush FallbackChromeSurface = new SolidColorBrush(Color.FromArgb(255, 0x00, 0x00, 0x00));
        private static readonly SolidColorBrush FallbackRegularAvatar = new SolidColorBrush(Color.FromArgb(255, 0x3A, 0x3A, 0x3A));
        private static readonly SolidColorBrush FallbackDivider = new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));

        public static SolidColorBrush Accent { get { return Lookup("AccentBrush", FallbackAccent); } }
        public static SolidColorBrush AccentDark { get { return Lookup("AccentDarkBrush", FallbackAccentDark); } }
        public static SolidColorBrush AccentLink { get { return Lookup("AccentLinkBrush", FallbackAccentLink); } }
        public static SolidColorBrush NeutralTile { get { return Lookup("NeutralTileBrush", FallbackNeutralTile); } }
        public static SolidColorBrush ChromeSurface { get { return Lookup("ChromeSurfaceBrush", FallbackChromeSurface); } }
        public static SolidColorBrush RegularAvatar { get { return Lookup("RegularAvatarBrush", FallbackRegularAvatar); } }
        public static SolidColorBrush Divider { get { return Lookup("SubtleDividerBrush", FallbackDivider); } }

        private static SolidColorBrush Lookup(string key, SolidColorBrush fallback)
        {
            var app = Application.Current;
            if (app != null && app.Resources != null && app.Resources.ContainsKey(key))
            {
                var brush = app.Resources[key] as SolidColorBrush;
                if (brush != null) return brush;
            }
            return fallback;
        }
    }
}
