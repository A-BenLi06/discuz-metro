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
    /// 手机端聚合首页（原生 WP 8.1 Hub / Panorama 垂直循环分栏，右侧可见相邻一列）。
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
                BuildHubSections();
                KickLoads(false);
            }
            else if (AppState.SectionsDirty || TheHub.Sections.Count == 0)
            {
                AppState.SectionsDirty = false;
                BuildHubSections();
                KickLoads(false);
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
                    await AppState.Overview.RefreshCountsAsync();
                }
            }
        }

        private async Task RefreshTilesAfterLoadAsync(IList<Task> tasks)
        {
            await AppState.Overview.RefreshCountsAsync();
            if (tasks != null && tasks.Count > 0)
            {
                try { await Task.WhenAll(tasks); }
                catch { }
                await AppState.Overview.RefreshCountsAsync();
            }
        }

        private void BuildHubSections()
        {
            TheHub.Sections.Clear();

            var overview = new HubSection
            {
                Header = Strings.Get("MyForums"),
                Tag = "overview",
                IsHeaderInteractive = false,
                Padding = new Thickness(0, 0, 12, 16),
                ContentTemplate = (DataTemplate)Resources["PhoneOverviewSectionTemplate"]
            };
            overview.DataContext = AppState.Overview;
            TheHub.Sections.Add(overview);

            var forumTemplate = (DataTemplate)Resources["ForumHubTemplate"];
            foreach (var s in AppState.Sessions)
            {
                var section = new HubSection
                {
                    Header = s.Site.Name,
                    Tag = s.Host,
                    IsHeaderInteractive = true,
                    Padding = new Thickness(0, 0, 12, 16),
                    ContentTemplate = forumTemplate
                };
                section.DataContext = s;
                TheHub.Sections.Add(section);
            }
        }

        private void OnSectionHeaderClick(object sender, HubSectionHeaderClickEventArgs e)
        {
            var host = e.Section.Tag as string;
            if (string.IsNullOrEmpty(host) || host == "overview")
            {
                return;
            }
            Nav.Go(typeof(DiscuzAssistant.Pages.BoardsPage), new SiteNavArgs { Host = host });
        }

        private void OnAllBoards(object sender, RoutedEventArgs e)
        {
            var key = ((FrameworkElement)sender).Tag as string;
            if (key != null)
                Nav.Go(typeof(DiscuzAssistant.Pages.BoardsPage), new SiteNavArgs { Host = key });
        }

        private void OnHeroBoardClick(object sender, RoutedEventArgs e)
        {
            var session = ((FrameworkElement)sender).Tag as ForumSession;
            if (session != null && session.HeroBoard != null && !session.HeroBoard.IsGroup)
            {
                var hb = session.HeroBoard;
                Nav.Go(typeof(DiscuzAssistant.Pages.ThreadsPage), new BoardNavArgs
                {
                    Host = session.Host,
                    Fid = hb.Fid,
                    Name = hb.Name,
                    IconUrl = hb.IconUrl,
                    IconIsDarkReady = hb.IconIsDarkReady,
                    ColorHex = hb.ColorHex
                });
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
            Nav.Go(typeof(DiscuzAssistant.Pages.ThreadsPage), new BoardNavArgs
            {
                Host = session.Host,
                Fid = board.Fid,
                Name = board.Name,
                IconUrl = board.IconUrl,
                IconIsDarkReady = board.IconIsDarkReady,
                ColorHex = board.ColorHex
            });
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
            Nav.Go(typeof(LibraryPagePhone));
        }

        private void OnBookmarks(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(LibraryPagePhone), DiscuzAssistant.Pages.LibraryPage.BookmarksView);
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
