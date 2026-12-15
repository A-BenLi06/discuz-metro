using System;
using Windows.Storage;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 持久化阅读排版与 Metro 平台显示偏好（跨桌面 SettingsFlyout 与双端设置页共享）。
    /// </summary>
    public static class ReadingPrefs
    {
        private const string FontSizeKey = "PrefBodyFontSize";
        private const string LineSpacingKey = "PrefLineSpacingMode";
        private const string NoImageKey = "PrefNoImageMode";
        private const string LiveTileKey = "PrefLiveTileEnabled";
        private const string LegacyCertKey = "PrefAllowLegacyCert";

        public static event EventHandler Changed;

        public static int CertPolicyVersion { get; private set; }

        public static double BodyFontSize
        {
            get
            {
                var raw = ReadValue(FontSizeKey);
                if (raw is double)
                {
                    var d = (double)raw;
                    if (d >= 14 && d <= 20) return d;
                }
                if (raw is int)
                {
                    var d = (double)(int)raw;
                    if (d >= 14 && d <= 20) return d;
                }
                return 16.0;
            }
            set
            {
                double clamped = value <= 14.5 ? 14.0 : value <= 17.0 ? 16.0 : value <= 19.0 ? 18.0 : 20.0;
                if (Math.Abs(BodyFontSize - clamped) < 0.01) return;
                WriteValue(FontSizeKey, clamped);
                RaiseChanged();
            }
        }

        /// <summary>0 = 紧凑 (1.45x)，1 = 舒适 (1.62x)，2 = 宽松 (1.85x)。</summary>
        public static int LineSpacingMode
        {
            get
            {
                var raw = ReadValue(LineSpacingKey);
                if (raw is int)
                {
                    int m = (int)raw;
                    if (m >= 0 && m <= 2) return m;
                }
                return 1;
            }
            set
            {
                int clamped = value < 0 ? 0 : value > 2 ? 2 : value;
                if (LineSpacingMode == clamped) return;
                WriteValue(LineSpacingKey, clamped);
                RaiseChanged();
            }
        }

        public static double BodyLineHeight
        {
            get
            {
                int mode = LineSpacingMode;
                double factor = mode == 0 ? 1.45 : mode == 2 ? 1.85 : 1.62;
                return Math.Round(BodyFontSize * factor);
            }
        }

        public static bool NoImageMode
        {
            get
            {
                var raw = ReadValue(NoImageKey);
                return raw is bool && (bool)raw;
            }
            set
            {
                if (NoImageMode == value) return;
                WriteValue(NoImageKey, value);
                RaiseChanged();
            }
        }

        public static bool LiveTileEnabled
        {
            get
            {
                var raw = ReadValue(LiveTileKey);
                return raw is bool ? (bool)raw : true;
            }
            set
            {
                if (LiveTileEnabled == value) return;
                WriteValue(LiveTileKey, value);
                if (!value)
                {
                    LiveTiles.Clear();
                }
                RaiseChanged();
            }
        }

        public static bool AllowLegacyCertFallback
        {
            get
            {
                var raw = ReadValue(LegacyCertKey);
                return raw is bool && (bool)raw;
            }
            set
            {
                if (AllowLegacyCertFallback == value) return;
                WriteValue(LegacyCertKey, value);
                CertPolicyVersion++;
                RaiseChanged();
            }
        }

        private static object ReadValue(string key)
        {
            try
            {
                var settings = ApplicationData.Current.LocalSettings;
                object v;
                if (settings != null && settings.Values.TryGetValue(key, out v))
                {
                    return v;
                }
            }
            catch
            {
                // 非完整应用容器或测试上下文允许回退默认值
            }
            return null;
        }

        private static void WriteValue(string key, object value)
        {
            try
            {
                var settings = ApplicationData.Current.LocalSettings;
                if (settings != null)
                {
                    settings.Values[key] = value;
                }
            }
            catch
            {
            }
        }

        private static void RaiseChanged()
        {
            var handler = Changed;
            if (handler != null)
            {
                handler(null, EventArgs.Empty);
            }
        }
    }
}
