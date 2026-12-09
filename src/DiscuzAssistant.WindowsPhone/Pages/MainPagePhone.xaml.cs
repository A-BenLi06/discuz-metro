using System;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.WindowsPhone.Pages
{
    /// <summary>
    /// 手机端聚合首页（Pivot）：我的论坛 + 每个论坛一个分区（wp81 重构，不缩放 Windows 页面）。
    /// </summary>
    public sealed partial class MainPagePhone : Page
    {
        private bool _initialized;

        public MainPagePhone()
        {
            InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (!_initialized)
            {
                _initialized = true;
                await AppState.InitializeAsync();
                OverviewList.ItemsSource = AppState.Sessions;
                BuildPivotSections();
                KickLoads(false);
            }
            else if (AppState.SectionsDirty)
            {
                AppState.SectionsDirty = false;
                BuildPivotSections();
            }
        }

        private void BuildPivotSections()
        {
            for (var i = ThePivot.Items.Count - 1; i >= 1; i--)
            {
                ThePivot.Items.RemoveAt(i);
            }

            foreach (var s in AppState.Sessions)
            {
                var session = s;
                var list = new ListView
                {
                    // WP8.1 的枚举投影没有 SelectionMode.None；Single + IsItemClickEnabled 行为一致
                    SelectionMode = global::Windows.UI.Xaml.Controls.ListViewSelectionMode.Single,
                    IsItemClickEnabled = true,
                    ItemTemplate = (DataTemplate)Resources["BoardRowTemplate"],
                    Margin = new Thickness(0, 4, 0, 0)
                };
                list.SetBinding(ListView.ItemsSourceProperty,
                    new Windows.UI.Xaml.Data.Binding { Source = session, Path = new Windows.UI.Xaml.PropertyPath("Boards") });
                list.DataContext = session;
                list.ItemClick += OnBoardClick;

                var pivot = new PivotItem
                {
                    Header = new TextBlock
                    {
                        Text = session.Site.Name,
                        FontSize = 22,
                        FontWeight = Windows.UI.Text.FontWeights.Light
                    },
                    Content = list,
                    Tag = session.Host
                };
                ThePivot.Items.Add(pivot);
            }
        }

        private void OnBoardClick(object sender, ItemClickEventArgs e)
        {
            var board = e.ClickedItem as Board;
            var list = sender as FrameworkElement;
            var session = list != null ? list.DataContext as ForumSession : null;
            if (board == null || board.IsGroup || session == null)
            {
                return;
            }
            Nav.Go(typeof(DiscuzAssistant.Pages.ThreadsPage),
                new BoardNavArgs { Host = session.Host, Fid = board.Fid, Name = board.Name });
        }

        private void OnSiteClick(object sender, ItemClickEventArgs e)
        {
            var session = e.ClickedItem as ForumSession;
            if (session != null)
            {
                Nav.Go(typeof(DiscuzAssistant.Pages.LoginPage), new SiteNavArgs { Host = session.Host });
            }
        }

        private static void KickLoads(bool force)
        {
            foreach (var s in AppState.Sessions)
            {
                var session = s;
                var ignored = session.LoadAsync(force);
            }
        }

        private void OnAddForum(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(DiscuzAssistant.Pages.AddForumPage));
        }

        private void OnLibrary(object sender, RoutedEventArgs e) { Nav.Go(typeof(DiscuzAssistant.Pages.LibraryPage)); }

        private void OnManage(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(DiscuzAssistant.Pages.ManageForumsPage));
        }

        private void OnRefresh(object sender, RoutedEventArgs e)
        {
            KickLoads(true);
        }
    }
}
