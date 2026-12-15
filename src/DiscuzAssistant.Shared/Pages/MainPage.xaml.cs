using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 聚合首页（HubPage）：横向分组区块 + SemanticZoom 分区总览 + 动态磁贴同步。
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private sealed class HubSectionHeaderModel : ObservableBase
        {
            private string _title;
            private string _subtitle;
            private string _watermark;
            private string _iconUrl;
            private string _initial;

            public string Title { get { return _title; } set { Set(ref _title, value); } }
            public string Subtitle { get { return _subtitle; } set { Set(ref _subtitle, value); } }
            public string Watermark { get { return _watermark; } set { Set(ref _watermark, value); } }
            public string IconUrl { get { return _iconUrl; } set { Set(ref _iconUrl, value); } }
            public string Initial { get { return _initial; } set { Set(ref _initial, value); } }
            public Visibility IconVisibility { get; set; }
            public SolidColorBrush ColorBrush { get; set; }

            public override string ToString()
            {
                return Title ?? "";
            }
        }

        private bool _initialized;
        private bool? _lastVertical;
        private readonly TextBlock _hubTitle;
        private readonly Func<bool> _dismissZoomHandler;
        private readonly List<Action> _headerSubscriptions = new List<Action>();

        public MainPage()
        {
            InitializeComponent();
            MetroTopNav.Attach(this, "home");
            _hubTitle = new TextBlock
            {
                Text = "论坛助手Metro",
                Style = (Style)Application.Current.Resources["PageTitleTextStyle"]
            };
            TheHub.Header = _hubTitle;
            _dismissZoomHandler = DismissZoomOutView;
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            AppShortcuts.RegisterPageActions(
                () => KickLoads(true),
                () => Nav.Go(typeof(LibraryPage)));
            AppShortcuts.PushOverlay(_dismissZoomHandler);
            ErrorBar.FlushPending();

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
                    var ignored = AppState.Overview.RefreshCountsAsync();
                }
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            AppShortcuts.PopOverlay(_dismissZoomHandler);
            AppShortcuts.ClearPageActions();
            base.OnNavigatedFrom(e);
        }

        private bool DismissZoomOutView()
        {
            if (!HomeZoom.IsZoomedInViewActive)
            {
                HomeZoom.IsZoomedInViewActive = true;
                return true;
            }
            return false;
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

        private void BuildSections()
        {
            foreach (var unsub in _headerSubscriptions) unsub();
            _headerSubscriptions.Clear();
            TheHub.Sections.Clear();
            _lastVertical = null;

            var headerTemplate = (DataTemplate)Resources["HubSectionHeaderTemplate"];

            // 8.1 的 HubSection 没有 Content 属性：数据放在 DataContext 上，
            // ContentTemplate 内的 {Binding} 会取到它。
            var overview = new HubSection
            {
                Header = new HubSectionHeaderModel
                {
                    Title = Strings.Get("MyForums"),
                    Subtitle = string.Format("共 {0} 个已订阅论坛", AppState.Sessions.Count),
                    Watermark = "坛",
                    IconVisibility = Visibility.Collapsed,
                    ColorBrush = MetroColors.Accent
                },
                HeaderTemplate = headerTemplate,
                Tag = "overview",
                IsHeaderInteractive = false,
                ContentTemplate = (DataTemplate)Resources["OverviewSectionTemplate"]
            };
            overview.DataContext = AppState.Overview;
            TheHub.Sections.Add(overview);

            foreach (var s in AppState.Sessions)
            {
                var session = s;
                var headerModel = new HubSectionHeaderModel
                {
                    Title = session.Site.Name,
                    Subtitle = session.AccountSummary,
                    Watermark = session.Initial,
                    IconUrl = session.SiteIconUrl,
                    Initial = session.Initial,
                    IconVisibility = Visibility.Visible,
                    ColorBrush = session.ColorBrush
                };
                System.ComponentModel.PropertyChangedEventHandler onChanged = (sender, args) =>
                {
                    if (args.PropertyName == "SiteIconUrl") headerModel.IconUrl = session.SiteIconUrl;
                    else if (args.PropertyName == "SiteName")
                    {
                        headerModel.Title = session.SiteName;
                        headerModel.Initial = session.Initial;
                        headerModel.Watermark = session.Initial;
                    }
                    else if (args.PropertyName == "AccountSummary") headerModel.Subtitle = session.AccountSummary;
                };
                session.PropertyChanged += onChanged;
                _headerSubscriptions.Add(() => session.PropertyChanged -= onChanged);

                var section = new HubSection
                {
                    Header = headerModel,
                    HeaderTemplate = headerTemplate,
                    Tag = session.Host,
                    IsHeaderInteractive = true,
                    ContentTemplate = (DataTemplate)Resources["SiteSectionTemplate"]
                };
                section.DataContext = session;
                TheHub.Sections.Add(section);
            }
            HubZoomOutGrid.ItemsSource = TheHub.SectionHeaders;
            ArrangeHub(HomeZoom.ActualWidth > 0 ? HomeZoom.ActualWidth : Window.Current.Bounds.Width);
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
            TheHub.Padding = new Thickness(inset, vertical ? 14 : 36, 24, 0);
            _hubTitle.FontSize = vertical ? 34 : width < 1024 ? 44 : 56;

            bool templateChanged = !_lastVertical.HasValue || _lastVertical.Value != vertical;
            _lastVertical = vertical;

            foreach (var section in TheHub.Sections)
            {
                double leading = section == TheHub.Sections[0] ? inset : 0;
                section.Width = vertical ? width : 400 + leading;
                section.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                section.VerticalContentAlignment = vertical ? VerticalAlignment.Top : VerticalAlignment.Stretch;
                section.Padding = vertical ? new Thickness(inset, 10, inset, 18) : new Thickness(leading, 56, 48, 24);

                if (templateChanged)
                {
                    var tag = section.Tag as string;
                    if (tag == "overview")
                    {
                        section.ContentTemplate = (DataTemplate)Resources[vertical ? "OverviewSectionVerticalTemplate" : "OverviewSectionTemplate"];
                    }
                    else
                    {
                        section.ContentTemplate = (DataTemplate)Resources[vertical ? "SiteSectionVerticalTemplate" : "SiteSectionTemplate"];
                    }
                }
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

        private void OnAllBoardsClick(object sender, RoutedEventArgs e)
        {
            var host = ((FrameworkElement)sender).Tag as string;
            if (!string.IsNullOrEmpty(host))
            {
                Nav.Go(typeof(BoardsPage), new SiteNavArgs { Host = host });
            }
        }

        private void OnBoardTileClick(object sender, ItemClickEventArgs e)
        {
            var board = e.ClickedItem as Board;
            var session = ((FrameworkElement)sender).DataContext as ForumSession;
            OpenBoard(session, board);
        }

        private void OnHeroBoardClick(object sender, RoutedEventArgs e)
        {
            var session = ((FrameworkElement)sender).Tag as ForumSession;
            if (session != null && session.HeroBoard != null)
            {
                OpenBoard(session, session.HeroBoard);
            }
        }

        private void OnVerticalBoardClick(object sender, RoutedEventArgs e)
        {
            var board = ((FrameworkElement)sender).DataContext as Board;
            if (board == null) return;
            var session = AppState.Sessions.FirstOrDefault(s => s.BoardTiles.Contains(board));
            OpenBoard(session, board);
        }

        private static void OpenBoard(ForumSession session, Board board)
        {
            if (board == null || session == null || board.IsGroup)
            {
                return;
            }
            Nav.Go(typeof(ThreadsPage), new BoardNavArgs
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
                Nav.Go(typeof(BoardsPage), new SiteNavArgs { Host = session.Host });
            }
        }

        private void OnVerticalSiteClick(object sender, RoutedEventArgs e)
        {
            var session = ((FrameworkElement)sender).DataContext as ForumSession;
            if (session != null)
            {
                Nav.Go(typeof(BoardsPage), new SiteNavArgs { Host = session.Host });
            }
        }

        private void OnSiteLoginClick(object sender, RoutedEventArgs e)
        {
            var host = ((FrameworkElement)sender).Tag as string;
            if (!string.IsNullOrEmpty(host))
            {
                Nav.Go(typeof(LoginPage), new SiteNavArgs { Host = host });
            }
        }

        private void OnAddForum(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(AddForumPage));
        }

        private void OnLibrary(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(LibraryPage));
        }

        private void OnManage(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(ManageForumsPage));
        }

        private void OnRefresh(object sender, RoutedEventArgs e)
        {
            KickLoads(true);
        }

        private void OnAbout(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(AboutPage));
        }

        private void OnToggleSemanticZoom(object sender, RoutedEventArgs e)
        {
            HomeZoom.ToggleActiveView();
        }
    }
}
