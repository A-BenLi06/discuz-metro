using System;
using System.Threading.Tasks;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DiscuzAssistant.Windows
{
    /// <summary>
    /// 设置魅力项：关于 + 网络说明 + 清缓存。
    /// </summary>
    public sealed partial class AboutFlyout : SettingsFlyout
    {
        public AboutFlyout()
        {
            InitializeComponent();
        }

        private async void OnClearCache(object sender, RoutedEventArgs e)
        {
            foreach (var s in AppState.Sessions)
            {
                await SiteCache.ClearAsync(s.Host);
            }
            DoneText.Visibility = Visibility.Visible;
            var ignored = Task.Delay(2500);
        }
    }
}
