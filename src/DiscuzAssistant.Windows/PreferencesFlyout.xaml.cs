using System;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DiscuzAssistant.Windows
{
    /// <summary>
    /// Windows 8.1 设置魅力页：阅读字号、行距、省流无图与动态磁贴控制。
    /// </summary>
    public sealed partial class PreferencesFlyout : SettingsFlyout
    {
        private bool _syncing;

        public PreferencesFlyout()
        {
            InitializeComponent();
            SyncControls();
        }

        private void SyncControls()
        {
            _syncing = true;
            try
            {
                double sz = ReadingPrefs.BodyFontSize;
                SetOptionStyle(Size14Btn, Math.Abs(sz - 14.0) < 0.1);
                SetOptionStyle(Size16Btn, Math.Abs(sz - 16.0) < 0.1);
                SetOptionStyle(Size18Btn, Math.Abs(sz - 18.0) < 0.1);
                SetOptionStyle(Size20Btn, Math.Abs(sz - 20.0) < 0.1);

                int line = ReadingPrefs.LineSpacingMode;
                SetOptionStyle(Line0Btn, line == 0);
                SetOptionStyle(Line1Btn, line == 1);
                SetOptionStyle(Line2Btn, line == 2);

                NoImageToggle.IsOn = ReadingPrefs.NoImageMode;
                LiveTileToggle.IsOn = ReadingPrefs.LiveTileEnabled;
                LegacyCertToggle.IsOn = ReadingPrefs.AllowLegacyCertFallback;
                PreviewText.FontSize = sz;
                PreviewText.LineHeight = ReadingPrefs.BodyLineHeight;
            }
            finally
            {
                _syncing = false;
            }
        }

        private static void SetOptionStyle(Button btn, bool active)
        {
            btn.Background = active ? MetroColors.Accent : MetroColors.NeutralTile;
        }

        private void OnSize14(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 14.0; SyncControls(); }
        private void OnSize16(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 16.0; SyncControls(); }
        private void OnSize18(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 18.0; SyncControls(); }
        private void OnSize20(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 20.0; SyncControls(); }

        private void OnLine0(object sender, RoutedEventArgs e) { ReadingPrefs.LineSpacingMode = 0; SyncControls(); }
        private void OnLine1(object sender, RoutedEventArgs e) { ReadingPrefs.LineSpacingMode = 1; SyncControls(); }
        private void OnLine2(object sender, RoutedEventArgs e) { ReadingPrefs.LineSpacingMode = 2; SyncControls(); }

        private void OnNoImageToggled(object sender, RoutedEventArgs e)
        {
            if (_syncing) return;
            ReadingPrefs.NoImageMode = NoImageToggle.IsOn;
        }

        private void OnLiveTileToggled(object sender, RoutedEventArgs e)
        {
            if (_syncing) return;
            ReadingPrefs.LiveTileEnabled = LiveTileToggle.IsOn;
            if (ReadingPrefs.LiveTileEnabled)
            {
                LiveTiles.UpdateFromSessions(AppState.Sessions, AppState.Overview.BookmarkCount);
            }
        }

        private void OnLegacyCertToggled(object sender, RoutedEventArgs e)
        {
            if (_syncing) return;
            ReadingPrefs.AllowLegacyCertFallback = LegacyCertToggle.IsOn;
        }

        private async void OnClearHistory(object sender, RoutedEventArgs e)
        {
            SearchHistory.Clear();
            ReadingHistory.Clear();
            DoneText.Visibility = Visibility.Visible;
            await Task.Delay(2500);
            DoneText.Visibility = Visibility.Collapsed;
        }
    }
}
