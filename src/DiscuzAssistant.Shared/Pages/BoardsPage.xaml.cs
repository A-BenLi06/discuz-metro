using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 单个论坛的板块页（SectionPage）：分组列表 + 语义缩放分组地图，
    /// 具备加载 / 内容 / 空 / 错误四种状态。
    /// </summary>
    public sealed partial class BoardsPage : Page
    {
        private ForumSession _session;
        private string _host;
        private string _lastError;

        public BoardsPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this, HeaderGrid, ContentRoot);
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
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

            Regroup();
            await RefreshAsync(false);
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
                        // 子板块：挂在父板块所在分组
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
            ShowState(string.IsNullOrEmpty(_lastError) && _session.Boards.Count > 0 ? "loading" : "loading");
            Busy.IsActive = true;
            try
            {
                await _session.LoadAsync(force);
                Regroup();

                if (_session.Boards.Count > 0)
                {
                    _lastError = null;
                    ShowState("content");
                }
                else if (!string.IsNullOrEmpty(_session.Status))
                {
                    _lastError = _session.Status;
                    ErrorText.Text = _lastError;
                    ShowState("error");
                }
                else
                {
                    ShowState("empty");
                }
            }
            catch (Exception ex)
            {
                _lastError = "加载失败：" + ex.Message;
                ErrorText.Text = _lastError;
                ShowState("error");
            }
            finally
            {
                Busy.IsActive = false;
                LoginButton.Visibility = _session.LoggedIn ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        private void OnBoardClick(object sender, ItemClickEventArgs e)
        {
            var board = e.ClickedItem as Board;
            if (board == null || board.IsGroup)
            {
                return;
            }
            Nav.Go(typeof(ThreadsPage), new BoardNavArgs { Host = _host, Fid = board.Fid, Name = board.Name });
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
