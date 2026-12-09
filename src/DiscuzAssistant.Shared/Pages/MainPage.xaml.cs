using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 聚合首页（HubPage）：横向分组区块，把所有已添加论坛归中呈现。
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private bool _initialized;

        public MainPage()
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
            }

            if (AppState.SectionsDirty || TheHub.Sections.Count == 0)
            {
                BuildSections();
                AppState.SectionsDirty = false;
                KickLoads(false);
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

        private void BuildSections()
        {
            TheHub.Sections.Clear();

            // 8.1 的 HubSection 没有 Content 属性：数据放在 DataContext 上，
            // ContentTemplate 内的 {Binding} 会取到它。
            var overview = new HubSection
            {
                Header = Strings.Get("MyForums"),
                Tag = "overview",
                IsHeaderInteractive = false,
                ContentTemplate = (DataTemplate)Resources["OverviewSectionTemplate"]
            };
            overview.DataContext = AppState.Overview;
            TheHub.Sections.Add(overview);

            foreach (var s in AppState.Sessions)
            {
                var section = new HubSection
                {
                    Header = s.Site.Name,
                    Tag = s.Host,
                    IsHeaderInteractive = true,
                    ContentTemplate = (DataTemplate)Resources["SiteSectionTemplate"]
                };
                section.DataContext = s;
                TheHub.Sections.Add(section);
            }
            ArrangeHub(TheHub.ActualWidth);
        }

        private void OnHubSizeChanged(object sender, SizeChangedEventArgs e)
        {
            ArrangeHub(e.NewSize.Width);
        }

        private void ArrangeHub(double width)
        {
            if (width <= 0) return;
            bool vertical = width < 680;
            TheHub.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
            double inset = vertical ? 20 : width < 1024 ? 48 : 96;
            TheHub.Padding = new Thickness(inset, vertical ? 18 : 40, 24, 0);
            foreach (var section in TheHub.Sections)
            {
                double leading = section == TheHub.Sections[0] ? inset : 0;
                section.Width = vertical ? width : 392 + leading;
                section.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                section.VerticalContentAlignment = vertical ? VerticalAlignment.Top : VerticalAlignment.Stretch;
                section.Padding = vertical ? new Thickness(inset, 12, inset, 16) : new Thickness(leading, 56, 48, 24);
            }
        }

        private void OnBookmarks(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(LibraryPage), LibraryPage.BookmarksView);
        }

        private void OnSectionHeaderClick(object sender, HubSectionHeaderClickEventArgs args)
        {
            var host = args.Section.Tag as string;
            if (string.IsNullOrEmpty(host) || host == "overview")
            {
                return;
            }
            Nav.Go(typeof(BoardsPage), new SiteNavArgs { Host = host });
        }

        private void OnBoardTileClick(object sender, ItemClickEventArgs e)
        {
            var board = e.ClickedItem as Board;
            var session = ((FrameworkElement)sender).DataContext as ForumSession;
            if (board == null || session == null || board.IsGroup)
            {
                return;
            }
            Nav.Go(typeof(ThreadsPage), new BoardNavArgs { Host = session.Host, Fid = board.Fid, Name = board.Name });
        }

        private void OnSiteClick(object sender, ItemClickEventArgs e)
        {
            var session = e.ClickedItem as ForumSession;
            if (session != null)
            {
                Nav.Go(typeof(LoginPage), new SiteNavArgs { Host = session.Host });
            }
        }

        private void OnAddForum(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(AddForumPage));
        }

        private void OnLibrary(object sender, RoutedEventArgs e) { Nav.Go(typeof(DiscuzAssistant.Pages.LibraryPage)); }

        private void OnManage(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(ManageForumsPage));
        }

        private void OnRefresh(object sender, RoutedEventArgs e)
        {
            KickLoads(true);
        }
    }
}
