using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 板块帖子列表（SectionPage）：增量加载，具备加载/内容/空/错误状态。
    /// </summary>
    public sealed partial class ThreadsPage : Page
    {
        private ForumSession _session;
        private BoardNavArgs _args;
        private IncrementalList<ThreadItem> _list;
        private int _page;
        private bool _lastPage;
        private int _perPage = 20;

        public ThreadsPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this, HeaderGrid, ContentRoot);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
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

            TitleText.Text = _args.Name;
            SubText.Text = _session.Site.Name;
            Reset();
        }

        private void Reset()
        {
            _page = 0;
            _lastPage = false;
            _list = new IncrementalList<ThreadItem>(LoadNextPageAsync);
            TheList.ItemsSource = _list;
            EmptyPanel.Visibility = Visibility.Collapsed;
            LoadingPanel.Visibility = Visibility.Visible;
            var ignored = _list.LoadMoreItemsAsync(20);
            UpdateBar();
        }

        private void UpdateBar()
        {
            NewThreadButton.IsEnabled = _session.LoggedIn;
            LoginButton.Visibility = _session.LoggedIn ? Visibility.Collapsed : Visibility.Visible;
        }

        private async Task<IList<ThreadItem>> LoadNextPageAsync()
        {
            Busy.IsActive = true;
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
                    if (data.ThreadsCount > 0)
                    {
                        SubText.Text = string.Format("{0} · 共 {1} 个主题", _session.Site.Name, data.ThreadsCount);
                    }
                    _perPage = data.PerPage > 0 ? data.PerPage : 20;
                    if (data.Threads.Count == 0)
                    {
                        LoadingPanel.Visibility = Visibility.Collapsed;
                        EmptyTitle.Text = "这个板块还没有帖子";
                        EmptyPanel.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        LoadingPanel.Visibility = Visibility.Collapsed;
                    }
                }
                _lastPage = data.IsLastPage;
                return data.Threads;
            }
            catch (Exception ex)
            {
                var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Normal,
                    () =>
                    {
                        ErrorBar.Show("加载失败：" + ex.Message);
                        if (_page == 1 && TheList.Items.Count == 0)
                        {
                            LoadingPanel.Visibility = Visibility.Collapsed;
                            EmptyTitle.Text = "加载失败，请稍后重试";
                            EmptyPanel.Visibility = Visibility.Visible;
                        }
                    });
                return null;
            }
            finally
            {
                Busy.IsActive = false;
                UpdateBar();
            }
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
                ErrorBar.Show("发帖前请先登录。");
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
