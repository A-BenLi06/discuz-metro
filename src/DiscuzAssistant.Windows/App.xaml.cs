using System;
using DiscuzAssistant.Helpers;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.UI.ApplicationSettings;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Windows
{
    /// <summary>
    /// Windows 8.1 头部应用入口。
    /// </summary>
    sealed partial class App : Application
    {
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
                Window.Current.Content = rootFrame;
                SettingsPane.GetForCurrentView().CommandsRequested += OnCommandsRequested;
                MetroTopNav.OpenSettingsFlyout = () => new PreferencesFlyout().ShowIndependent();
            }

            if (rootFrame.Content == null)
            {
                if (!rootFrame.Navigate(typeof(DiscuzAssistant.Pages.MainPage), e.Arguments))
                {
                    throw new Exception("无法创建主页。");
                }
            }

            Window.Current.Activate();
            AppShortcuts.AttachWindow();

            if (!string.IsNullOrEmpty(e.Arguments))
            {
                var ignored = SecondaryTiles.HandleLaunchArgumentsAsync(e.Arguments);
            }
        }

        private void OnCommandsRequested(SettingsPane sender, SettingsPaneCommandsRequestedEventArgs args)
        {
            args.Request.ApplicationCommands.Add(new SettingsCommand("reading", "阅读与显示", handler =>
            {
                new PreferencesFlyout().Show();
            }));
            args.Request.ApplicationCommands.Add(new SettingsCommand("about", "关于", handler =>
            {
                new AboutFlyout().Show();
            }));
        }
    }
}
