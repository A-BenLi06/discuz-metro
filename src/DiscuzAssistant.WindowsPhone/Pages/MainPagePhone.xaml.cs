using System.Collections.Generic;
using System.Threading.Tasks;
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
            ErrorBar.FlushPending();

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
                await UpdateOverviewCountsAsync();
            }
            else
            {
                var pending = new List<Task>();
                foreach (var s in AppState.Sessions)
                {
                    if (s.BoardsDirty)
                    {
                        s.BoardsDirty = false;
                        pending.Add(s.LoadAsync(true));
                    }
                }
                if (pending.Count > 0)
                {
                    var ignored = RefreshTilesAfterLoadAsync(pending);
                }
                else
                {
                    await UpdateOverviewCountsAsync();
                }
            }
        }

        private async Task UpdateOverviewCountsAsync()
        {
            await AppState.Overview.RefreshCountsAsync();
            SiteCountBadge.Text = AppState.Overview.SiteCountText;
            BookmarkCountBadge.Text = AppState.Overview.BookmarkCountText;
            LatestTileSubtitle.Text = AppState.Overview.LatestSubtitle;
            SavedTileSubtitle.Text = AppState.Overview.SavedSubtitle;
        }

        private async Task RefreshTilesAfterLoadAsync(IList<Task> tasks)
        {
            await UpdateOverviewCountsAsync();
            if (tasks != null && tasks.Count > 0)
            {
                try { await Task.WhenAll(tasks); }
                catch { }
                await UpdateOverviewCountsAsync();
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
                var pivot = new PivotItem
                {
                    Header = session.Site.Name,
                    Content = session,
                    ContentTemplate = (DataTemplate)Resources["ForumPivotTemplate"],
                    Tag = session.Host
                };
                ThePivot.Items.Add(pivot);
            }
        }

        private void OnAllBoards(object sender, RoutedEventArgs e)
        {
            var key = ((FrameworkElement)sender).Tag as string;
            if (key != null)
                Nav.Go(typeof(DiscuzAssistant.Pages.BoardsPage), new SiteNavArgs { Host = key });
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
                Nav.Go(typeof(DiscuzAssistant.Pages.BoardsPage), new SiteNavArgs { Host = session.Host });
            }
        }

        private void OnSiteLoginClick(object sender, RoutedEventArgs e)
        {
            var host = ((FrameworkElement)sender).Tag as string;
            if (!string.IsNullOrEmpty(host))
            {
                Nav.Go(typeof(DiscuzAssistant.Pages.LoginPage), new SiteNavArgs { Host = host });
            }
        }

        private void KickLoads(bool force)
        {
            var tasks = new List<Task>();
            foreach (var s in AppState.Sessions)
            {
                s.BoardsDirty = false;
                tasks.Add(s.LoadAsync(force));
            }
            var ignored = RefreshTilesAfterLoadAsync(tasks);
        }

        private void OnAddForum(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(DiscuzAssistant.Pages.AddForumPage));
        }

        private void OnLibrary(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(DiscuzAssistant.Pages.LibraryPage));
        }

        private void OnBookmarks(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(DiscuzAssistant.Pages.LibraryPage), DiscuzAssistant.Pages.LibraryPage.BookmarksView);
        }

        private void OnManage(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(DiscuzAssistant.Pages.ManageForumsPage));
        }

        private void OnRefresh(object sender, RoutedEventArgs e)
        {
            KickLoads(true);
        }

        private void OnAbout(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(DiscuzAssistant.Pages.AboutPage));
        }
    }
}
