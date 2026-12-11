using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    public sealed partial class LibraryPage : Page
    {
        public const string BookmarksView = "bookmarks";
        private enum View { Latest, Search, Saved }

        private static readonly SolidColorBrush ActiveTabBrush = new SolidColorBrush(Colors.White);
        private static readonly SolidColorBrush InactiveTabBrush = new SolidColorBrush(Color.FromArgb(0x66, 255, 255, 255));
        private static readonly SolidColorBrush InactiveChipBrush = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255));
        private static readonly SolidColorBrush TransparentBrush = new SolidColorBrush(Colors.Transparent);

        private View _view;
        private int _generation;
        private string _query = "";
        private string _selectedHost;
        private readonly List<ThreadItem> _allResults = new List<ThreadItem>();

        public LibraryPage()
        {
            InitializeComponent();
            MetroTopNav.Attach(this, "latest");
            PageLayout.Initialize(this, HeaderGrid, ControlsHost, Results);
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            AppShortcuts.RegisterPageActions(
                () => { var ignored = LoadAsync(_view, true); },
                () => { var ignored = Query.Focus(FocusState.Programmatic); });
            ErrorBar.FlushPending();

            if (e.NavigationMode == NavigationMode.Back)
            {
                if (_view == View.Saved)
                {
                    await LoadAsync(View.Saved, false);
                    return;
                }
                if (_allResults.Count > 0)
                {
                    UpdateTabVisuals();
                    UpdateSearchBarMode();
                    return;
                }
            }

            if (e.NavigationMode == NavigationMode.New)
            {
                _view = e.Parameter as string == BookmarksView ? View.Saved : View.Latest;
                _query = "";
                _selectedHost = null;
                Query.Text = "";
            }
            await LoadAsync(_view, false);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _generation++;
            AppShortcuts.ClearPageActions();
            base.OnNavigatedFrom(e);
        }

        private void UpdateTabVisuals()
        {
            TabLatestButton.Foreground = _view == View.Latest ? ActiveTabBrush : InactiveTabBrush;
            TabSearchButton.Foreground = _view == View.Search ? ActiveTabBrush : InactiveTabBrush;
            TabSavedButton.Foreground = _view == View.Saved ? ActiveTabBrush : InactiveTabBrush;

            TitleText.Text = Strings.Get(_view == View.Latest ? "LatestTitle" : _view == View.Search ? "SearchTitle" : "BookmarksTitle");
        }

        private void UpdateSearchBarMode()
        {
            if (_view == View.Saved)
            {
                SearchBarGrid.Visibility = _allResults.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                SearchButton.Visibility = Visibility.Collapsed;
                Query.PlaceholderText = Strings.Get("BookmarksFilterHint");
                ClearQueryButton.Visibility = string.IsNullOrEmpty(Query.Text) ? Visibility.Collapsed : Visibility.Visible;
            }
            else
            {
                SearchBarGrid.Visibility = Visibility.Visible;
                SearchButton.Visibility = Visibility.Visible;
                Query.PlaceholderText = Strings.Get("LibraryQueryHint");
                ClearQueryButton.Visibility = (_view == View.Search || !string.IsNullOrEmpty(Query.Text))
                    ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private async Task LoadAsync(View view, bool forceNetwork)
        {
            await AppState.InitializeAsync();
            var generation = ++_generation;
            _view = view;
            _selectedHost = null;

            UpdateTabVisuals();
            UpdateSearchBarMode();

            if (view == View.Search && string.IsNullOrWhiteSpace(_query))
            {
                _allResults.Clear();
                Results.ItemsSource = null;
                SiteFilterPanel.Children.Clear();
                SiteFilterScroll.Visibility = Visibility.Collapsed;
                PartialErrorPanel.Visibility = Visibility.Collapsed;
                Status.Text = "";
                RefreshSearchHistoryUi();
                ShowEmpty(Symbol.Find, "输入关键词搜索全部订阅论坛", "支持按标题关键词同时搜索 Discuz! X 与 Discourse 站点。", false);
                var ignored = Query.Focus(FocusState.Programmatic);
                return;
            }

            SearchHistoryPanel.Visibility = Visibility.Collapsed;

            if (forceNetwork || view != View.Saved)
            {
                _allResults.Clear();
                Results.ItemsSource = null;
                SiteFilterPanel.Children.Clear();
                SiteFilterScroll.Visibility = Visibility.Collapsed;
            }

            Status.Text = "";
            PartialErrorPanel.Visibility = Visibility.Collapsed;
            EmptyPanel.Visibility = Visibility.Collapsed;
            Busy.Visibility = Visibility.Visible;
            SystemTray.SetProgress(true, view == View.Search ? "正在搜索…" : "正在加载…");

            var errors = new List<string>();
            var perSite = new Dictionary<string, List<ThreadItem>>();

            try
            {
                if (view == View.Saved)
                {
                    _allResults.Clear();
                    foreach (var item in await BookmarkStore.ListAsync())
                    {
                        var session = AppState.Sessions.FirstOrDefault(s => s.Site.Id == item.Host);
                        if (session == null) continue;
                        item.Host = session.Host;
                        item.ForumName = session.Site.Name;
                        item.SiteColorBrush = session.ColorBrush;
                        item.IsSaved = true;
                        _allResults.Add(item);
                    }
                    UpdateSearchBarMode();
                }
                else
                {
                    var query = _query;
                    if (view == View.Search && !string.IsNullOrWhiteSpace(query))
                    {
                        SearchHistory.Add(query);
                    }
                    var tasks = AppState.Sessions.ToArray().Select(async session =>
                    {
                        try
                        {
                            var topics = view == View.Latest ? await session.Api.GetLatestAsync() : await session.Api.SearchAsync(query);
                            if (generation != _generation) return;
                            foreach (var topic in topics)
                            {
                                topic.Host = session.Host;
                                topic.ForumName = session.Site.Name;
                                topic.SiteColorBrush = session.ColorBrush;
                                topic.IsSaved = false;
                            }
                            lock (perSite)
                            {
                                perSite[session.Host] = topics;
                            }
                        }
                        catch (Exception ex)
                        {
                            lock (errors)
                            {
                                errors.Add(session.Site.Name + "：" + ex.Message);
                            }
                        }
                    });
                    await Task.WhenAll(tasks);

                    if (generation != _generation) return;

                    _allResults.Clear();
                    if (view == View.Latest)
                    {
                        foreach (var session in AppState.Sessions)
                        {
                            List<ThreadItem> list;
                            if (perSite.TryGetValue(session.Host, out list))
                            {
                                _allResults.AddRange(list);
                            }
                        }
                        var ordered = _allResults.OrderByDescending(t => t.Dateline).ToList();
                        _allResults.Clear();
                        _allResults.AddRange(ordered);
                    }
                    else
                    {
                        // 搜索结果混排：若所有结果均含时间戳则按时间降序；否则按站点穿插，避免无时间的 Discuz 结果沉底
                        var flat = perSite.Values.SelectMany(x => x).ToList();
                        bool allDated = flat.Count > 0 && flat.All(t => t.Dateline > DateTime.MinValue);
                        if (allDated)
                        {
                            _allResults.AddRange(flat.OrderByDescending(t => t.Dateline));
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
                                    if (i < q.Count) _allResults.Add(q[i]);
                                }
                            }
                        }
                    }
                }

                if (generation != _generation) return;

                BuildSiteChips();
                ApplyFilter();

                if (view == View.Latest && _allResults.Count > 0)
                {
                    LiveTiles.UpdateFromLatest(_allResults, AppState.Overview.BookmarkCount);
                }

                if (errors.Count > 0)
                {
                    PartialErrorText.Text = string.Join("\n", errors);
                    PartialErrorPanel.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                if (generation == _generation)
                {
                    Status.Text = "";
                    ErrorBar.ShowError(ex.Message);
                }
            }
            finally
            {
                if (generation == _generation)
                {
                    Busy.Visibility = Visibility.Collapsed;
                    SystemTray.SetProgress(false);
                }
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
                    Foreground = ActiveTabBrush,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(12, 6, 12, 6),
                    Margin = new Thickness(0, 0, 8, 0),
                    FontSize = 13,
                    MinHeight = 32
                };
                btn.Click += async (s, e) =>
                {
                    Query.Text = captured;
                    _query = captured;
                    await LoadAsync(View.Search, true);
                };
                SearchHistoryChips.Children.Add(btn);
            }
        }

        private void OnClearSearchHistory(object sender, RoutedEventArgs e)
        {
            SearchHistory.Clear();
            RefreshSearchHistoryUi();
        }

        private void BuildSiteChips()
        {
            SiteFilterPanel.Children.Clear();
            if (_allResults.Count == 0)
            {
                SiteFilterScroll.Visibility = Visibility.Collapsed;
                return;
            }

            var grouped = AppState.Sessions
                .Select(s => new { Session = s, Count = _allResults.Count(t => t.Host == s.Host) })
                .Where(x => x.Count > 0)
                .ToList();

            if (grouped.Count <= 1)
            {
                SiteFilterScroll.Visibility = Visibility.Collapsed;
                return;
            }

            SiteFilterScroll.Visibility = Visibility.Visible;
            SiteFilterPanel.Children.Add(CreateChip(null, string.Format("全部 ({0})", _allResults.Count), null));
            foreach (var g in grouped)
            {
                SiteFilterPanel.Children.Add(CreateChip(g.Session.Host, string.Format("{0} ({1})", g.Session.Site.Name, g.Count), g.Session.ColorBrush));
            }
        }

        private Button CreateChip(string host, string label, SolidColorBrush color)
        {
            bool active = _selectedHost == host;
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
                FontWeight = active ? global::Windows.UI.Text.FontWeights.SemiBold : global::Windows.UI.Text.FontWeights.Normal,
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
            btn.Click += OnSiteChipClick;
            return btn;
        }

        private void OnSiteChipClick(object sender, RoutedEventArgs e)
        {
            _selectedHost = ((FrameworkElement)sender).Tag as string;
            BuildSiteChips();
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            IEnumerable<ThreadItem> view = _allResults;
            if (!string.IsNullOrEmpty(_selectedHost))
            {
                view = view.Where(t => t.Host == _selectedHost);
            }
            if (_view == View.Saved && !string.IsNullOrWhiteSpace(Query.Text))
            {
                var kw = Query.Text.Trim();
                view = view.Where(t =>
                    (!string.IsNullOrEmpty(t.Subject) && t.Subject.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(t.ForumName) && t.ForumName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            var filtered = view.ToList();
            Results.ItemsSource = filtered;

            if (filtered.Count == 0)
            {
                Status.Text = "";
                if (_view == View.Saved)
                {
                    if (_allResults.Count == 0)
                    {
                        ShowEmpty(Symbol.Favorite, "还没有收藏任何主题", Strings.Get("NoBookmarks"), true);
                    }
                    else
                    {
                        ShowEmpty(Symbol.Filter, "没有符合筛选条件的收藏", "试试更换或清空筛选关键词。", false);
                    }
                }
                else if (_view == View.Search)
                {
                    ShowEmpty(Symbol.Find, "没有找到匹配的主题", "请尝试更换关键词，或检查站点访客搜索权限。", false);
                }
                else
                {
                    ShowEmpty(Symbol.List, "暂无可显示的最新主题", "点击右上角刷新重试，或检查已订阅站点的访问权限。", false);
                }
            }
            else
            {
                EmptyPanel.Visibility = Visibility.Collapsed;
                Status.Text = string.Format(Strings.Get("TopicCount"), filtered.Count);
            }
        }

        private void ShowEmpty(Symbol icon, string title, string hint, bool showLatestAction)
        {
            EmptyIcon.Symbol = icon;
            EmptyTitle.Text = title;
            EmptyHint.Text = hint;
            EmptyActionButton.Visibility = showLatestAction ? Visibility.Visible : Visibility.Collapsed;
            EmptyPanel.Visibility = Visibility.Visible;
        }

        private async void OnSearch(object sender, RoutedEventArgs e)
        {
            if (_view == View.Saved)
            {
                ApplyFilter();
                return;
            }
            _query = Query.Text.Trim();
            if (_query.Length > 0)
            {
                await LoadAsync(View.Search, true);
            }
            else if (_view == View.Search)
            {
                await LoadAsync(View.Latest, true);
            }
        }

        private void OnQueryTextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateSearchBarMode();
            if (_view == View.Saved)
            {
                ApplyFilter();
            }
        }

        private async void OnClearQuery(object sender, RoutedEventArgs e)
        {
            Query.Text = "";
            _query = "";
            if (_view == View.Search)
            {
                await LoadAsync(View.Latest, false);
            }
            else
            {
                ApplyFilter();
            }
        }

        private void OnKey(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                OnSearch(sender, e);
            }
        }

        private async void OnLatest(object sender, RoutedEventArgs e)
        {
            if (_view == View.Latest && _allResults.Count > 0) return;
            _query = "";
            Query.Text = "";
            await LoadAsync(View.Latest, false);
        }

        private async void OnSearchTab(object sender, RoutedEventArgs e)
        {
            _view = View.Search;
            UpdateTabVisuals();
            UpdateSearchBarMode();
            if (string.IsNullOrWhiteSpace(_query))
            {
                await LoadAsync(View.Search, false);
            }
            else
            {
                await LoadAsync(View.Search, false);
            }
        }

        private async void OnSaved(object sender, RoutedEventArgs e)
        {
            Query.Text = "";
            await LoadAsync(View.Saved, false);
        }

        private async void OnRefresh(object sender, RoutedEventArgs e)
        {
            await LoadAsync(_view, true);
        }

        private async void OnRemoveBookmark(object sender, RoutedEventArgs e)
        {
            var item = ((FrameworkElement)sender).Tag as ThreadItem;
            if (item == null) return;
            var session = AppState.Find(item.Host);
            var siteId = session != null ? session.Site.Id : item.Host;
            await BookmarkStore.ToggleAsync(siteId, item.Tid, item.Subject);
            _allResults.Remove(item);
            UpdateSearchBarMode();
            BuildSiteChips();
            ApplyFilter();
            var ignored = AppState.Overview.RefreshCountsAsync();
            ErrorBar.ShowInfo("已取消收藏。");
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }

        private void OnOpen(object sender, ItemClickEventArgs e)
        {
            var topic = (ThreadItem)e.ClickedItem;
            Nav.Go(typeof(ThreadPage), new ThreadNavArgs { Host = topic.Host, Tid = topic.Tid, Subject = topic.Subject });
        }
    }
}
