using System;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    public sealed partial class AboutPage : Page
    {
        private bool _syncing;

        public AboutPage()
        {
            InitializeComponent();
            MetroTopNav.Attach(this, "about");
            PageLayout.Initialize(this, HeaderGrid, ContentScroll);
            var v = global::Windows.ApplicationModel.Package.Current.Id.Version;
#if WINDOWS_PHONE_APP
            VersionText.Text = string.Format("版本 {0}.{1}.{2} · Windows Phone 8.1", v.Major, v.Minor, v.Build);
#else
            VersionText.Text = string.Format("版本 {0}.{1}.{2} · Windows 8.1", v.Major, v.Minor, v.Build);
#endif
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            SyncSettingsUi();
        }

        private void SyncSettingsUi()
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

        private void OnSize14(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 14.0; SyncSettingsUi(); }
        private void OnSize16(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 16.0; SyncSettingsUi(); }
        private void OnSize18(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 18.0; SyncSettingsUi(); }
        private void OnSize20(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 20.0; SyncSettingsUi(); }

        private void OnLine0(object sender, RoutedEventArgs e) { ReadingPrefs.LineSpacingMode = 0; SyncSettingsUi(); }
        private void OnLine1(object sender, RoutedEventArgs e) { ReadingPrefs.LineSpacingMode = 1; SyncSettingsUi(); }
        private void OnLine2(object sender, RoutedEventArgs e) { ReadingPrefs.LineSpacingMode = 2; SyncSettingsUi(); }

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
            ErrorBar.ShowInfo(LegacyCertToggle.IsOn
                ? "已开启旧系统 HTTPS 证书兼容，返回列表刷新即可重连。"
                : "已恢复严格 HTTPS 证书链校验。");
        }

        private async void OnClearCache(object sender, RoutedEventArgs e)
        {
            foreach (var s in AppState.Sessions)
            {
                await SiteCache.ClearAsync(s.Host);
                s.BoardsDirty = true;
            }
            ErrorBar.ShowSuccess("论坛缓存已清空。");
        }

        private void OnClearHistory(object sender, RoutedEventArgs e)
        {
            SearchHistory.Clear();
            ReadingHistory.Clear();
            ErrorBar.ShowSuccess("搜索与阅读记录已清空。");
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }
    }
}
