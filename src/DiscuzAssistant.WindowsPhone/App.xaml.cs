using System;
using DiscuzAssistant.Helpers;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.WindowsPhone
{
    /// <summary>
    /// Windows Phone 8.1 头部应用入口。
    /// </summary>
    sealed partial class App : Application
    {
        private static bool _backHandlerAttached;

        public App()
        {
            InitializeComponent();
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            Frame rootFrame = Window.Current.Content as Frame;

            if (rootFrame == null)
            {
                rootFrame = new Frame();
                rootFrame.CacheSize = 10;
                rootFrame.ContentTransitions = new Windows.UI.Xaml.Media.Animation.TransitionCollection
                {
                    new Windows.UI.Xaml.Media.Animation.NavigationThemeTransition()
                };
                Window.Current.Content = rootFrame;

                AttachBackHandler(rootFrame);
                ApplyStatusBarTheme();
            }

            if (rootFrame.Content == null)
            {
                // 手机端使用重构后的 Pivot 首页（不缩放 Windows 版 Hub）
                rootFrame.Navigate(typeof(Pages.MainPagePhone), e.Arguments);
            }

            // 确保应用窗口处于活动状态
            Window.Current.Activate();

            if (!string.IsNullOrEmpty(e.Arguments))
            {
                var ignored = SecondaryTiles.HandleLaunchArgumentsAsync(e.Arguments);
            }
        }

        private static void AttachBackHandler(Frame rootFrame)
        {
            if (_backHandlerAttached)
            {
                return;
            }
            _backHandlerAttached = true;

            Windows.Phone.UI.Input.HardwareButtons.BackPressed += (sender, args) =>
            {
                if (AppShortcuts.TryDismissOverlay())
                {
                    args.Handled = true;
                    return;
                }
                if (rootFrame != null && rootFrame.CanGoBack)
                {
                    args.Handled = true;
                    rootFrame.GoBack();
                }
            };
        }

        private static void ApplyStatusBarTheme()
        {
            try
            {
                var bar = Windows.UI.ViewManagement.StatusBar.GetForCurrentView();
                bar.BackgroundColor = Windows.UI.Colors.Black;
                bar.BackgroundOpacity = 1;
                bar.ForegroundColor = Windows.UI.Colors.White;
            }
            catch
            {
                // 个别模拟器场景可能没有状态栏
            }
        }
    }
}
