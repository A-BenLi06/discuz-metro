using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 板块帖子列表（SectionPage）：增量加载，支持返回保持位置、固定磁贴与分享。
    /// </summary>
    public sealed partial class ThreadsPage : Page
    {
        private static readonly SolidColorBrush WhiteBrush = new SolidColorBrush(Colors.White);
        private static readonly SolidColorBrush TransparentBrush = new SolidColorBrush(Colors.Transparent);

        private ForumSession _session;
        private BoardNavArgs _args;
        private IncrementalList<ThreadItem> _list;
        private int _page;
        private bool _lastPage;
        private string _loadedKey;

        public ThreadsPage()
        {
            InitializeComponent();
            MetroTopNav.Attach(this, "threads");
            PageLayout.Initialize(this, HeaderGrid, TheList);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            AppShortcuts.RegisterPageActions(Reset);
            try { DataTransferManager.GetForCurrentView().DataRequested += OnShareDataRequested; }
            catch { }
            ErrorBar.FlushPending();

            _args = e.Parameter as BoardNavArgs;
            if (_args == null)
            {
                Nav.Back();
                return;
            }
            _session = AppState.Find(_args.Host);
            if (_session == null)
            {
                Nav.Back();
                return;
            }

            var key = _args.Host + "|" + _args.Fid;
            UpdatePinUi();
            if (e.NavigationMode == NavigationMode.Back && _loadedKey == key && _list != null)
            {
                UpdateBar();
                if (AppState.ThreadsDirtyKey == key)
                {
                    AppState.ThreadsDirtyKey = null;
                    Reset();
                }
                return;
            }

            _loadedKey = key;
            if (AppState.ThreadsDirtyKey == key) AppState.ThreadsDirtyKey = null;
            TitleText.Text = string.IsNullOrEmpty(_args.Name) ? _session.Site.Name : _args.Name;
            SubText.Text = _session.Site.Name;
            SiteAccentBar.Fill = _session.ColorBrush;
            var cachedBoard = _session.FindBoard(_args.Fid);
            var iconUrl = !string.IsNullOrEmpty(_args.IconUrl) ? _args.IconUrl : (cachedBoard != null ? cachedBoard.IconUrl : null);
            var darkReady = !string.IsNullOrEmpty(_args.IconUrl) ? _args.IconIsDarkReady : (cachedBoard != null && cachedBoard.IconIsDarkReady);
            var colorHex = !string.IsNullOrEmpty(_args.ColorHex) ? _args.ColorHex : (cachedBoard != null ? cachedBoard.ColorHex : null);
            ApplyBoardHeaderIcon(TitleText.Text, iconUrl, darkReady, colorHex);
            Reset();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            try { DataTransferManager.GetForCurrentView().DataRequested -= OnShareDataRequested; }
            catch { }
            AppShortcuts.ClearPageActions();
            base.OnNavigatedFrom(e);
        }

        private void OnPageSizeChanged(object sender, SizeChangedEventArgs e)
        {
            bool compact = e.NewSize.Width < 600;
            if (compact)
            {
                Grid.SetRow(HeaderActions, 1);
                Grid.SetColumn(HeaderActions, 1);
                Grid.SetColumnSpan(HeaderActions, 2);
                HeaderActions.Margin = new Thickness(0, 8, 0, 0);
            }
            else
            {
                Grid.SetRow(HeaderActions, 0);
                Grid.SetColumn(HeaderActions, 2);
                Grid.SetColumnSpan(HeaderActions, 1);
                HeaderActions.Margin = new Thickness(12, 0, 0, 0);
            }
        }

        private void ApplyBoardHeaderIcon(string name, string iconUrl, bool iconIsDarkReady, string colorHex)
        {
            var n = (name ?? "").Trim();
            BoardIconBox.FallbackText = n.Length == 0 ? (_session != null ? _session.Initial : "?") : StringInfo.GetNextTextElement(n);
            Brush fallbackBrush = _session != null ? _session.ColorBrush : MetroColors.NeutralTile;
            if (!string.IsNullOrEmpty(colorHex))
            {
                var hex = colorHex.Trim().TrimStart('#');
                if (hex.Length == 6)
                {
                    fallbackBrush = AppPalette.Brush("#" + hex);
                }
            }
            BoardIconBox.FallbackBrush = fallbackBrush;
            BoardIconBox.LightBacking = !iconIsDarkReady;
            BoardIconBox.IconUrl = iconUrl;
        }

        private void Reset()
        {
            _page = 0;
            _lastPage = false;
            SubBoardsPanel.Visibility = Visibility.Collapsed;
            SubBoardsList.ItemsSource = null;
            _list = new IncrementalList<ThreadItem>(LoadNextPageAsync);
            TheList.ItemsSource = _list;
            EmptyPanel.Visibility = Visibility.Collapsed;
            LoadingPanel.Visibility = Visibility.Visible;
            var ignored = _list.LoadMoreItemsAsync(20);
            UpdateBar();
        }

        private void UpdateBar()
        {
            bool loggedIn = _session != null && _session.LoggedIn;
            LoginButton.Visibility = loggedIn ? Visibility.Collapsed : Visibility.Visible;
            LoginHeaderButton.Visibility = loggedIn ? Visibility.Collapsed : Visibility.Visible;
            UpdatePinUi();
        }

        private void UpdatePinUi()
        {
            if (_args == null) return;
            bool pinned = SecondaryTiles.IsBoardPinned(_args.Host, _args.Fid);
            var accent = MetroColors.Accent;
            PinHeaderIcon.Symbol = pinned ? Symbol.UnPin : Symbol.Pin;
            PinHeaderButton.Background = pinned ? accent : TransparentBrush;
            PinHeaderButton.BorderBrush = pinned ? accent : WhiteBrush;
            PinHeaderLabel.Text = pinned ? "已固定" : "固定";
            PinButton.Icon = new SymbolIcon(pinned ? Symbol.UnPin : Symbol.Pin);
            PinButton.Label = pinned ? "取消固定" : "固定板块";
        }

        private async void OnTogglePin(object sender, RoutedEventArgs e)
        {
            if (_session == null || _args == null) return;
            PinHeaderButton.IsEnabled = false;
            PinButton.IsEnabled = false;
            try
            {
                bool pinned = await SecondaryTiles.ToggleBoardPinAsync(_session, _args.Fid, TitleText.Text, PinHeaderButton);
                UpdatePinUi();
                ErrorBar.ShowSuccess(pinned ? "已将此板块固定到开始屏幕。" : "已从开始屏幕取消固定。");
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError("操作失败：" + ex.Message);
            }
            finally
            {
                PinHeaderButton.IsEnabled = true;
                PinButton.IsEnabled = true;
            }
        }

        private void OnShareBoard(object sender, RoutedEventArgs e)
        {
            try { DataTransferManager.ShowShareUI(); }
            catch (Exception ex) { ErrorBar.ShowError("无法调出系统分享：" + ex.Message); }
        }

        private void OnShareDataRequested(DataTransferManager sender, DataRequestedEventArgs args)
        {
            if (_session == null || _args == null) return;
            var boardTitle = string.IsNullOrWhiteSpace(TitleText.Text) ? _session.Site.Name : TitleText.Text;
            var baseUrl = _session.Site.BaseUrl.TrimEnd('/');
            var url = _session.Site.Engine == ForumEngine.Discourse
                ? string.Format("{0}/c/{1}", baseUrl, _args.Fid)
                : string.Format("{0}/forum.php?mod=forumdisplay&fid={1}", baseUrl, _args.Fid);
            Uri link;
            var dp = args.Request.Data;
            dp.Properties.Title = string.Format("{0} - {1}", boardTitle, _session.Site.Name);
            dp.Properties.Description = _session.Site.Name + " 板块链接";
            if (Uri.TryCreate(url, UriKind.Absolute, out link))
            {
                dp.SetWebLink(link);
            }
            dp.SetText(string.Format("{0}（{1}）\n{2}", boardTitle, _session.Site.Name, url));
        }

        private async Task<IList<ThreadItem>> LoadNextPageAsync()
        {
            Busy.IsActive = true;
            SystemTray.SetProgress(true, "正在加载帖子…");
            try
            {
                if (_lastPage) return new List<ThreadItem>();
                _page++;
                var data = await _session.Api.GetThreadsAsync(_args.Fid, _page, 0);
                if (_page == 1)
                {
                    if (!string.IsNullOrEmpty(data.ForumName))
                    {
                        TitleText.Text = data.ForumName;
                    }
                    var cachedBoard = _session.FindBoard(_args.Fid);
                    if (!string.IsNullOrEmpty(data.ForumIconUrl) && cachedBoard != null && string.IsNullOrEmpty(cachedBoard.IconUrl))
                    {
                        cachedBoard.IconUrl = data.ForumIconUrl;
                        cachedBoard.IconIsDarkReady = data.ForumIconIsDarkReady;
                    }
                    var resolvedIcon = !string.IsNullOrEmpty(data.ForumIconUrl)
                        ? data.ForumIconUrl
                        : (!string.IsNullOrEmpty(_args.IconUrl) ? _args.IconUrl : (cachedBoard != null ? cachedBoard.IconUrl : null));
                    var resolvedDarkReady = !string.IsNullOrEmpty(data.ForumIconUrl)
                        ? data.ForumIconIsDarkReady
                        : (!string.IsNullOrEmpty(_args.IconUrl) ? _args.IconIsDarkReady : (cachedBoard != null && cachedBoard.IconIsDarkReady));
                    var resolvedColor = !string.IsNullOrEmpty(data.ForumColorHex)
                        ? data.ForumColorHex
                        : (!string.IsNullOrEmpty(_args.ColorHex) ? _args.ColorHex : (cachedBoard != null ? cachedBoard.ColorHex : null));
                    ApplyBoardHeaderIcon(TitleText.Text, resolvedIcon, resolvedDarkReady, resolvedColor);

                    if (data.SubBoards != null && data.SubBoards.Count > 0)
                    {
                        SubBoardsList.ItemsSource = data.SubBoards;
                        SubBoardsPanel.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        SubBoardsPanel.Visibility = Visibility.Collapsed;
                        SubBoardsList.ItemsSource = null;
                    }

                    if (data.ThreadsCount > 0)
                    {
                        SubText.Text = string.Format("{0} · 共 {1} 个主题", _session.Site.Name, NumFmt.Compact(data.ThreadsCount));
                    }
                    LoadingPanel.Visibility = Visibility.Collapsed;
                    if (data.Threads.Count == 0 && (data.SubBoards == null || data.SubBoards.Count == 0))
                    {
                        EmptyTitle.Text = "这个板块还没有帖子";
                        EmptyHint.Text = "点击下方按钮刷新，或稍后再试。";
                        EmptyPanel.Visibility = Visibility.Visible;
                    }
                    LiveTiles.UpdateBoardSecondaryTile(_args.Host, _args.Fid, TitleText.Text, _session.Site.Name, data.Threads);
                }
                _lastPage = data.IsLastPage;
                return data.Threads;
            }
            catch (Exception ex)
            {
                var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Normal,
                    () =>
                    {
                        ErrorBar.ShowError("加载失败：" + ex.Message);
                        if (_page == 1 && TheList.Items.Count == 0)
                        {
                            LoadingPanel.Visibility = Visibility.Collapsed;
                            EmptyTitle.Text = "加载失败";
                            EmptyHint.Text = ex.Message;
                            EmptyPanel.Visibility = Visibility.Visible;
                        }
                    });
                return null;
            }
            finally
            {
                Busy.IsActive = false;
                SystemTray.SetProgress(false);
                UpdateBar();
            }
        }

        private void OnSubBoardClick(object sender, RoutedEventArgs e)
        {
            var board = ((FrameworkElement)sender).Tag as Board;
            if (board == null || board.IsGroup)
            {
                return;
            }
            Nav.Go(typeof(ThreadsPage), new BoardNavArgs
            {
                Host = _args.Host,
                Fid = board.Fid,
                Name = board.Name,
                IconUrl = board.IconUrl,
                IconIsDarkReady = board.IconIsDarkReady,
                ColorHex = board.ColorHex
            });
        }

        private void OnThreadClick(object sender, ItemClickEventArgs e)
        {
            var t = e.ClickedItem as ThreadItem;
            if (t == null)
            {
                return;
            }
            Nav.Go(typeof(ThreadPage), new ThreadNavArgs { Host = _args.Host, Tid = t.Tid, Subject = t.Subject });
        }

        private void OnRefresh(object sender, RoutedEventArgs e)
        {
            Reset();
        }

        private void OnNewThread(object sender, RoutedEventArgs e)
        {
            if (!_session.LoggedIn)
            {
                Nav.Go(typeof(LoginPage), new SiteNavArgs
                {
                    Host = _args.Host,
                    ReturnOnSuccess = true,
                    Hint = string.Format("登录「{0}」后即可发表新主题。", _session.Site.Name)
                });
                return;
            }
            Nav.Go(typeof(NewThreadPage), new NewThreadNavArgs { Host = _args.Host, Fid = _args.Fid, ForumName = _args.Name });
        }

        private void OnLogin(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(LoginPage), new SiteNavArgs { Host = _args.Host });
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }
    }
}
