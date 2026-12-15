using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Pages;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.System;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.WindowsPhone.Pages
{
    /// <summary>
    /// 手机端主题中心（WP 8.1 原生 Pivot 循环标签：最新主题 / 全站搜索 / 我的收藏）。
    /// </summary>
    public sealed partial class LibraryPagePhone : Page
    {
        private static readonly SolidColorBrush ActiveChipTextBrush = new SolidColorBrush(Colors.White);
        private static readonly SolidColorBrush InactiveChipBrush = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255));
        private static readonly SolidColorBrush TransparentBrush = new SolidColorBrush(Colors.Transparent);

        private bool _ready;
        private int _latestGen;
        private int _searchGen;
        private bool _latestLoaded;
        private string _latestHost;
        private string _searchHost;
        private string _savedHost;
        private string _activeQuery = "";

        private readonly List<ThreadItem> _latestAll = new List<ThreadItem>();
        private readonly List<ThreadItem> _searchAll = new List<ThreadItem>();
        private readonly List<ThreadItem> _savedAll = new List<ThreadItem>();

        public LibraryPagePhone()
        {
            InitializeComponent();
            SavedFilterBox.PlaceholderText = Strings.Get("BookmarksFilterHint");
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            ErrorBar.FlushPending();
            AppShortcuts.RegisterPageActions(() => { var ignored = RefreshCurrentAsync(); });

            _ready = false;
            if (e.NavigationMode == NavigationMode.New)
            {
                bool openSaved = (e.Parameter as string) == LibraryPage.BookmarksView;
                ThePivot.SelectedIndex = openSaved ? 2 : 0;
            }
            _ready = true;

            await EnsureActiveLoadedAsync(e.NavigationMode == NavigationMode.Back);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _latestGen++;
            _searchGen++;
            AppShortcuts.ClearPageActions();
            SystemTray.SetProgress(false);
            base.OnNavigatedFrom(e);
        }

        private async void OnPivotSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_ready) return;
            await EnsureActiveLoadedAsync(false);
        }

        private async Task EnsureActiveLoadedAsync(bool isBack)
        {
            int idx = ThePivot.SelectedIndex;
            if (idx == 0)
            {
                if (!_latestLoaded && !isBack)
                {
                    await LoadLatestAsync(false);
                }
            }
            else if (idx == 1)
            {
                if (string.IsNullOrWhiteSpace(_activeQuery))
                {
                    ShowSearchPrompt();
                }
            }
            else if (idx == 2)
            {
                await LoadSavedAsync();
            }
        }

        private async Task RefreshCurrentAsync()
        {
            int idx = ThePivot.SelectedIndex;
            if (idx == 0)
            {
                await LoadLatestAsync(true);
            }
            else if (idx == 1)
            {
                await RunSearchAsync();
            }
            else
            {
                await LoadSavedAsync();
            }
        }

        private async Task LoadLatestAsync(bool force)
        {
            if (!force && _latestLoaded && _latestAll.Count > 0) return;
            await AppState.InitializeAsync();
            int gen = ++_latestGen;

            _latestHost = null;
            _latestAll.Clear();
            LatestResults.ItemsSource = null;
            LatestFilterScroll.Visibility = Visibility.Collapsed;
            LatestFilterPanel.Children.Clear();
            LatestPartialError.Visibility = Visibility.Collapsed;
            LatestEmpty.Visibility = Visibility.Collapsed;
            LatestStatus.Text = "";
            LatestBusy.Visibility = Visibility.Visible;
            SystemTray.SetProgress(true, "正在加载最新主题…");

            var errors = new List<string>();
            var perSite = new Dictionary<string, List<ThreadItem>>();

            try
            {
                var tasks = AppState.Sessions.ToArray().Select(async session =>
                {
                    try
                    {
                        var topics = await session.Api.GetLatestAsync();
                        if (gen != _latestGen) return;
                        foreach (var topic in topics)
                        {
                            topic.Host = session.Host;
                            topic.ForumName = session.Site.Name;
                            topic.SiteColorBrush = session.ColorBrush;
                            topic.IsSaved = false;
                        }
                        lock (perSite) { perSite[session.Host] = topics; }
                    }
                    catch (Exception ex)
                    {
                        lock (errors) { errors.Add(session.Site.Name + "：" + ex.Message); }
                    }
                });
                await Task.WhenAll(tasks);
                if (gen != _latestGen) return;

                var combined = new List<ThreadItem>();
                foreach (var session in AppState.Sessions)
                {
                    List<ThreadItem> list;
                    if (perSite.TryGetValue(session.Host, out list))
                    {
                        combined.AddRange(list);
                    }
                }
                _latestAll.AddRange(combined.OrderByDescending(t => t.Dateline));
                _latestLoaded = true;

                BuildSiteChips(LatestFilterScroll, LatestFilterPanel, _latestAll, _latestHost, host =>
                {
                    _latestHost = host;
                    RefreshLatestFilter();
                });
                RefreshLatestFilter();

                if (_latestAll.Count > 0)
                {
                    LiveTiles.UpdateFromLatest(_latestAll, AppState.Overview.BookmarkCount);
                }

                if (errors.Count > 0)
                {
                    LatestPartialErrorText.Text = string.Join("\n", errors);
                    LatestPartialError.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                if (gen == _latestGen)
                {
                    LatestStatus.Text = "";
                    ErrorBar.ShowError(ex.Message);
                }
            }
            finally
            {
                if (gen == _latestGen)
                {
                    LatestBusy.Visibility = Visibility.Collapsed;
                    SystemTray.SetProgress(false);
                }
            }
        }

        private void RefreshLatestFilter()
        {
            var filtered = (string.IsNullOrEmpty(_latestHost)
                ? _latestAll
                : _latestAll.Where(t => t.Host == _latestHost)).ToList();
            LatestResults.ItemsSource = filtered;
            if (filtered.Count == 0)
            {
                LatestStatus.Text = "";
                LatestEmptyTitle.Text = "暂无可显示的最新主题";
                LatestEmptyHint.Text = "点击底部刷新重试，或检查已订阅站点的访问权限。";
                LatestEmpty.Visibility = Visibility.Visible;
            }
            else
            {
                LatestEmpty.Visibility = Visibility.Collapsed;
                LatestStatus.Text = string.Format(Strings.Get("TopicCount"), filtered.Count);
            }
        }

        private void ShowSearchPrompt()
        {
            _searchAll.Clear();
            SearchResults.ItemsSource = null;
            SearchFilterPanel.Children.Clear();
            SearchFilterScroll.Visibility = Visibility.Collapsed;
            SearchPartialError.Visibility = Visibility.Collapsed;
            SearchStatus.Text = "";
            RefreshSearchHistoryUi();
            SearchEmptyTitle.Text = "输入关键词搜索全部订阅论坛";
            SearchEmptyHint.Text = "支持按标题关键词同时搜索 Discuz! X 与 Discourse 站点。";
            SearchEmpty.Visibility = Visibility.Visible;
        }

        private async Task RunSearchAsync()
        {
            var query = SearchQuery.Text.Trim();
            _activeQuery = query;
            ClearSearchButton.Visibility = string.IsNullOrEmpty(SearchQuery.Text) ? Visibility.Collapsed : Visibility.Visible;

            if (string.IsNullOrWhiteSpace(query))
            {
                ShowSearchPrompt();
                return;
            }

            await AppState.InitializeAsync();
            int gen = ++_searchGen;
            SearchHistory.Add(query);
            SearchHistoryPanel.Visibility = Visibility.Collapsed;

            _searchHost = null;
            _searchAll.Clear();
            SearchResults.ItemsSource = null;
            SearchFilterPanel.Children.Clear();
            SearchFilterScroll.Visibility = Visibility.Collapsed;
            SearchPartialError.Visibility = Visibility.Collapsed;
            SearchEmpty.Visibility = Visibility.Collapsed;
            SearchStatus.Text = "";
            SearchBusy.Visibility = Visibility.Visible;
            SystemTray.SetProgress(true, "正在搜索…");

            var errors = new List<string>();
            var perSite = new Dictionary<string, List<ThreadItem>>();

            try
            {
                var tasks = AppState.Sessions.ToArray().Select(async session =>
                {
                    try
                    {
                        var topics = await session.Api.SearchAsync(query);
                        if (gen != _searchGen) return;
                        foreach (var topic in topics)
                        {
                            topic.Host = session.Host;
                            topic.ForumName = session.Site.Name;
                            topic.SiteColorBrush = session.ColorBrush;
                            topic.IsSaved = false;
                        }
                        lock (perSite) { perSite[session.Host] = topics; }
                    }
                    catch (Exception ex)
                    {
                        lock (errors) { errors.Add(session.Site.Name + "：" + ex.Message); }
                    }
                });
                await Task.WhenAll(tasks);
                if (gen != _searchGen) return;

                var flat = perSite.Values.SelectMany(x => x).ToList();
                bool allDated = flat.Count > 0 && flat.All(t => t.Dateline > DateTime.MinValue);
                if (allDated)
                {
                    _searchAll.AddRange(flat.OrderByDescending(t => t.Dateline));
                }
                else
                {
                    var queues = AppState.Sessions
                        .Select(s => perSite.ContainsKey(s.Host) ? perSite[s.Host] : null)
                        .Where(l => l != null && l.Count > 0)
                        .ToList();
                    int max = queues.Count == 0 ? 0 : queues.Max(q => q.Count);
                    for (int i = 0; i < max; i++)
                    {
                        foreach (var q in queues)
                        {
                            if (i < q.Count) _searchAll.Add(q[i]);
                        }
                    }
                }

                BuildSiteChips(SearchFilterScroll, SearchFilterPanel, _searchAll, _searchHost, host =>
                {
                    _searchHost = host;
                    RefreshSearchFilter();
                });
                RefreshSearchFilter();

                if (errors.Count > 0)
                {
                    SearchPartialErrorText.Text = string.Join("\n", errors);
                    SearchPartialError.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                if (gen == _searchGen)
                {
                    SearchStatus.Text = "";
                    ErrorBar.ShowError(ex.Message);
                }
            }
            finally
            {
                if (gen == _searchGen)
                {
                    SearchBusy.Visibility = Visibility.Collapsed;
                    SystemTray.SetProgress(false);
                }
            }
        }

        private void RefreshSearchFilter()
        {
            var filtered = (string.IsNullOrEmpty(_searchHost)
                ? _searchAll
                : _searchAll.Where(t => t.Host == _searchHost)).ToList();
            SearchResults.ItemsSource = filtered;
            if (filtered.Count == 0)
            {
                SearchStatus.Text = "";
                SearchEmptyTitle.Text = "没有找到匹配的主题";
                SearchEmptyHint.Text = "请尝试更换关键词，或检查站点访客搜索权限。";
                SearchEmpty.Visibility = Visibility.Visible;
            }
            else
            {
                SearchEmpty.Visibility = Visibility.Collapsed;
                SearchStatus.Text = string.Format(Strings.Get("TopicCount"), filtered.Count);
            }
        }

        private void RefreshSearchHistoryUi()
        {
            SearchHistoryChips.Children.Clear();
            var items = SearchHistory.Load();
            if (items.Count == 0)
            {
                SearchHistoryPanel.Visibility = Visibility.Collapsed;
                return;
            }
            SearchHistoryPanel.Visibility = Visibility.Visible;
            foreach (var word in items)
            {
                var captured = word;
                var btn = new Button
                {
                    Content = captured,
                    Background = MetroColors.NeutralTile,
                    Foreground = ActiveChipTextBrush,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(12, 6, 12, 6),
                    Margin = new Thickness(0, 0, 8, 0),
                    FontSize = 13,
                    MinHeight = 32
                };
                btn.Click += async (s, e) =>
                {
                    SearchQuery.Text = captured;
                    await RunSearchAsync();
                };
                SearchHistoryChips.Children.Add(btn);
            }
        }

        private async Task LoadSavedAsync()
        {
            await AppState.InitializeAsync();
            _savedAll.Clear();
            foreach (var item in await BookmarkStore.ListAsync())
            {
                var session = AppState.Sessions.FirstOrDefault(s => s.Site.Id == item.Host);
                if (session == null) continue;
                item.Host = session.Host;
                item.ForumName = session.Site.Name;
                item.SiteColorBrush = session.ColorBrush;
                item.IsSaved = true;
                _savedAll.Add(item);
            }

            if (_savedHost != null && !_savedAll.Any(t => t.Host == _savedHost))
            {
                _savedHost = null;
            }
            SavedFilterBox.Visibility = _savedAll.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            BuildSiteChips(SavedFilterScroll, SavedFilterPanel, _savedAll, _savedHost, host =>
            {
                _savedHost = host;
                RefreshSavedFilter();
            });
            RefreshSavedFilter();
        }

        private void RefreshSavedFilter()
        {
            IEnumerable<ThreadItem> view = _savedAll;
            if (!string.IsNullOrEmpty(_savedHost))
            {
                view = view.Where(t => t.Host == _savedHost);
            }
            var kw = SavedFilterBox.Text != null ? SavedFilterBox.Text.Trim() : "";
            if (kw.Length > 0)
            {
                view = view.Where(t =>
                    (!string.IsNullOrEmpty(t.Subject) && t.Subject.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(t.ForumName) && t.ForumName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            var filtered = view.ToList();
            SavedResults.ItemsSource = filtered;

            if (filtered.Count == 0)
            {
                SavedStatus.Text = "";
                if (_savedAll.Count == 0)
                {
                    SavedEmptyTitle.Text = "还没有收藏任何主题";
                    SavedEmptyHint.Text = Strings.Get("NoBookmarks");
                    SavedGoLatestButton.Visibility = Visibility.Visible;
                }
                else
                {
                    SavedEmptyTitle.Text = "没有符合筛选条件的收藏";
                    SavedEmptyHint.Text = "试试更换或清空筛选关键词。";
                    SavedGoLatestButton.Visibility = Visibility.Collapsed;
                }
                SavedEmpty.Visibility = Visibility.Visible;
            }
            else
            {
                SavedEmpty.Visibility = Visibility.Collapsed;
                SavedStatus.Text = string.Format(Strings.Get("TopicCount"), filtered.Count);
            }
        }

        private static void BuildSiteChips(
            ScrollViewer scroll,
            StackPanel panel,
            IList<ThreadItem> allItems,
            string selectedHost,
            Action<string> onSelect)
        {
            panel.Children.Clear();
            if (allItems.Count == 0)
            {
                scroll.Visibility = Visibility.Collapsed;
                return;
            }

            var grouped = AppState.Sessions
                .Select(s => new { Session = s, Count = allItems.Count(t => t.Host == s.Host) })
                .Where(x => x.Count > 0)
                .ToList();

            if (grouped.Count <= 1)
            {
                scroll.Visibility = Visibility.Collapsed;
                return;
            }

            scroll.Visibility = Visibility.Visible;
            panel.Children.Add(CreateChip(null, string.Format("全部 ({0})", allItems.Count), null, selectedHost == null, () =>
            {
                onSelect(null);
                BuildSiteChips(scroll, panel, allItems, null, onSelect);
            }));
            foreach (var g in grouped)
            {
                var capturedHost = g.Session.Host;
                panel.Children.Add(CreateChip(capturedHost, string.Format("{0} ({1})", g.Session.Site.Name, g.Count),
                    g.Session.ColorBrush, selectedHost == capturedHost, () =>
                    {
                        onSelect(capturedHost);
                        BuildSiteChips(scroll, panel, allItems, capturedHost, onSelect);
                    }));
            }
        }

        private static Button CreateChip(string host, string label, SolidColorBrush color, bool active, Action onClick)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (color != null)
            {
                sp.Children.Add(new Border
                {
                    Width = 8,
                    Height = 8,
                    Background = color,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                });
            }
            sp.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 14,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = active ? MetroColors.AccentLink : InactiveChipBrush,
                VerticalAlignment = VerticalAlignment.Center
            });

            var btn = new Button
            {
                Tag = host,
                Content = sp,
                Padding = new Thickness(0, 4, 0, 4),
                Margin = new Thickness(0, 0, 18, 0),
                MinWidth = 0,
                MinHeight = 28,
                BorderThickness = new Thickness(0),
                Background = TransparentBrush
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            ClearSearchButton.Visibility = string.IsNullOrEmpty(SearchQuery.Text) ? Visibility.Collapsed : Visibility.Visible;
        }

        private async void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                await RunSearchAsync();
            }
        }

        private async void OnSearchClick(object sender, RoutedEventArgs e)
        {
            await RunSearchAsync();
        }

        private void OnClearSearch(object sender, RoutedEventArgs e)
        {
            SearchQuery.Text = "";
            _activeQuery = "";
            ShowSearchPrompt();
        }

        private void OnClearSearchHistory(object sender, RoutedEventArgs e)
        {
            SearchHistory.Clear();
            RefreshSearchHistoryUi();
        }

        private void OnSavedFilterChanged(object sender, TextChangedEventArgs e)
        {
            RefreshSavedFilter();
        }

        private async void OnRemoveBookmark(object sender, RoutedEventArgs e)
        {
            var item = ((FrameworkElement)sender).Tag as ThreadItem;
            if (item == null) return;
            var session = AppState.Find(item.Host);
            var siteId = session != null ? session.Site.Id : item.Host;
            await BookmarkStore.ToggleAsync(siteId, item.Tid, item.Subject);
            _savedAll.Remove(item);
            SavedFilterBox.Visibility = _savedAll.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            BuildSiteChips(SavedFilterScroll, SavedFilterPanel, _savedAll, _savedHost, host =>
            {
                _savedHost = host;
                RefreshSavedFilter();
            });
            RefreshSavedFilter();
            var ignored = AppState.Overview.RefreshCountsAsync();
            ErrorBar.ShowInfo("已取消收藏。");
        }

        private void OnSwitchToLatest(object sender, RoutedEventArgs e)
        {
            ThePivot.SelectedIndex = 0;
        }

        private async void OnRefresh(object sender, RoutedEventArgs e)
        {
            await RefreshCurrentAsync();
        }

        private void OnOpen(object sender, ItemClickEventArgs e)
        {
            var topic = (ThreadItem)e.ClickedItem;
            Nav.Go(typeof(ThreadPage), new ThreadNavArgs { Host = topic.Host, Tid = topic.Tid, Subject = topic.Subject });
        }
    }
}
