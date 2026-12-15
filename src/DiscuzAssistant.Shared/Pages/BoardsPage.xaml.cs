using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.ViewModels;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 单个论坛的板块页（SectionPage）：分组列表 + 语义缩放分组地图，
    /// 具备加载 / 内容 / 空 / 错误四种状态。
    /// </summary>
    public sealed partial class BoardsPage : Page
    {
        private static readonly SolidColorBrush WhiteBrush = new SolidColorBrush(Colors.White);
        private static readonly SolidColorBrush TransparentBrush = new SolidColorBrush(Colors.Transparent);

        private ForumSession _session;
        private ForumSession _subscribedSession;
        private string _host;
        private string _loadedHost;

        public BoardsPage()
        {
            InitializeComponent();
            MetroTopNav.Attach(this, "boards");
            PageLayout.Initialize(this, HeaderGrid, TheList);
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            AppShortcuts.RegisterPageActions(() => { var ignored = RefreshAsync(true); });
            ErrorBar.FlushPending();

            var args = e.Parameter as SiteNavArgs;
            if (args == null)
            {
                Nav.Back();
                return;
            }
            _host = args.Host;
            _session = AppState.Find(_host);
            if (_session == null)
            {
                Nav.Back();
                return;
            }

            TitleText.Text = _session.Site.Name;
            HostText.Text = _session.Site.BaseUrl;
            SiteAccentBar.Fill = _session.ColorBrush;
            DetachSessionHandler();
            _subscribedSession = _session;
            _subscribedSession.PropertyChanged += OnSessionPropertyChanged;
            SyncSiteIcon();
            UpdateAccountButtons();
            UpdatePinUi();

            if (e.NavigationMode == NavigationMode.Back && _loadedHost == _host && _session.Boards.Count > 0)
            {
                if (_session.BoardsDirty)
                {
                    _session.BoardsDirty = false;
                    await RefreshAsync(true);
                }
                else
                {
                    ShowState("content");
                }
                return;
            }

            _loadedHost = _host;
            Regroup();
            await RefreshAsync(_session.BoardsDirty);
            _session.BoardsDirty = false;
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            DetachSessionHandler();
            AppShortcuts.ClearPageActions();
            base.OnNavigatedFrom(e);
        }

        private void DetachSessionHandler()
        {
            if (_subscribedSession != null)
            {
                _subscribedSession.PropertyChanged -= OnSessionPropertyChanged;
                _subscribedSession = null;
            }
        }

        private void OnSessionPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "SiteIconUrl" || e.PropertyName == "SiteName")
            {
                SyncSiteIcon();
            }
        }

        private void SyncSiteIcon()
        {
            if (_session == null) return;
            SiteIconBox.FallbackBrush = _session.ColorBrush;
            SiteIconBox.FallbackText = _session.Initial;
            SiteIconBox.IconUrl = _session.SiteIconUrl;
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

        private void UpdateAccountButtons()
        {
            bool loggedIn = _session != null && _session.LoggedIn;
            LoginButton.Visibility = loggedIn ? Visibility.Collapsed : Visibility.Visible;
            LoginHeaderLabel.Text = loggedIn ? _session.AccountActionLabel : "登录";
            EmptyLoginButton.Visibility = loggedIn ? Visibility.Collapsed : Visibility.Visible;
            ErrorLoginButton.Visibility = loggedIn ? Visibility.Collapsed : Visibility.Visible;
        }

        private void UpdatePinUi()
        {
            bool pinned = SecondaryTiles.IsSitePinned(_host);
            var accent = MetroColors.Accent;
            PinHeaderIcon.Symbol = pinned ? Symbol.UnPin : Symbol.Pin;
            PinHeaderButton.Background = pinned ? accent : TransparentBrush;
            PinHeaderButton.BorderBrush = pinned ? accent : WhiteBrush;
            PinHeaderLabel.Text = pinned ? "已固定" : "固定";
            PinButton.Icon = new SymbolIcon(pinned ? Symbol.UnPin : Symbol.Pin);
            PinButton.Label = pinned ? "取消固定" : "固定到开始";
        }

        private async void OnTogglePin(object sender, RoutedEventArgs e)
        {
            if (_session == null) return;
            PinHeaderButton.IsEnabled = false;
            PinButton.IsEnabled = false;
            try
            {
                bool pinned = await SecondaryTiles.ToggleSitePinAsync(_session, PinHeaderButton);
                UpdatePinUi();
                ErrorBar.ShowSuccess(pinned ? "已将此论坛固定到开始屏幕。" : "已从开始屏幕取消固定。");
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

        private void Regroup()
        {
            var groups = new ObservableCollection<GroupViewModel>();
            GroupViewModel fallback = null;
            var groupByFid = new Dictionary<string, GroupViewModel>();
            var groupByBoardFid = new Dictionary<string, GroupViewModel>();

            foreach (var b in _session.Boards)
            {
                if (b.IsGroup)
                {
                    var g = new GroupViewModel(b.Name);
                    groups.Add(g);
                    groupByFid[b.Fid] = g;
                }
                else
                {
                    GroupViewModel g;
                    if (!groupByFid.TryGetValue(b.ParentFid, out g))
                    {
                        if (!groupByBoardFid.TryGetValue(b.ParentFid, out g))
                        {
                            if (groups.Count == 0)
                            {
                                fallback = fallback ?? new GroupViewModel("板块");
                                groups.Add(fallback);
                            }
                            g = groups[0];
                        }
                    }
                    g.Items.Add(b);
                    groupByBoardFid[b.Fid] = g;
                }
            }

            ((CollectionViewSource)Resources["GroupsSource"]).Source = groups;
        }

        private void ShowState(string state)
        {
            LoadingPanel.Visibility = state == "loading" ? Visibility.Visible : Visibility.Collapsed;
            ErrorPanel.Visibility = state == "error" ? Visibility.Visible : Visibility.Collapsed;
            EmptyPanel.Visibility = state == "empty" ? Visibility.Visible : Visibility.Collapsed;
            TheZoom.Visibility = state == "content" ? Visibility.Visible : Visibility.Collapsed;
        }

        private async Task RefreshAsync(bool force)
        {
            ShowState(_session.Boards.Count > 0 ? "content" : "loading");
            Busy.IsActive = true;
            SystemTray.SetProgress(true, "正在读取板块…");
            try
            {
                await _session.LoadAsync(force);
                Regroup();

                if (_session.Boards.Count > 0)
                {
                    ShowState("content");
                }
                else if (!string.IsNullOrEmpty(_session.Status))
                {
                    ErrorText.Text = _session.Status;
                    ShowState("error");
                }
                else
                {
                    ShowState("empty");
                }
            }
            catch (Exception ex)
            {
                ErrorText.Text = "加载失败：" + ex.Message;
                ShowState("error");
            }
            finally
            {
                Busy.IsActive = false;
                SystemTray.SetProgress(false);
                UpdateAccountButtons();
            }
        }

        private void OnBoardClick(object sender, ItemClickEventArgs e)
        {
            var board = e.ClickedItem as Board;
            if (board == null || board.IsGroup)
            {
                return;
            }
            Nav.Go(typeof(ThreadsPage), new BoardNavArgs
            {
                Host = _host,
                Fid = board.Fid,
                Name = board.Name,
                IconUrl = board.IconUrl,
                IconIsDarkReady = board.IconIsDarkReady,
                ColorHex = board.ColorHex
            });
        }

        private async void OnRefresh(object sender, RoutedEventArgs e)
        {
            await RefreshAsync(true);
        }

        private void OnLogin(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(LoginPage), new SiteNavArgs { Host = _host });
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }
    }
}
