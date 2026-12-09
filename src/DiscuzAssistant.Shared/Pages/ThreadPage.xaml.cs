using System;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using Windows.UI;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 帖子详情：接口取 JSON → 本地渲染成 Metro 排版的 HTML（WebView），支持回复与翻页。
    /// </summary>
    public sealed partial class ThreadPage : Page
    {
        private ForumSession _session;
        private ThreadNavArgs _args;
        private ThreadDetail _detail;
        private int _page = 1;

        public ThreadPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this);
            WebView.DefaultBackgroundColor = Color.FromArgb(255, 0x1D, 0x1D, 0x1D);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _args = e.Parameter as ThreadNavArgs;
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
            TitleText.Text = string.IsNullOrEmpty(_args.Subject) ? "帖子" : _args.Subject;
            SubText.Text = _session.Site.Name;
            var ignored = LoadAsync(1);
        }

        private async Task LoadAsync(int page)
        {
            Busy.IsActive = true;
            try
            {
                var detail = await _session.Api.GetThreadAsync(_args.Tid, page, 0);
                _detail = detail;
                _page = page;

                var html = HtmlComposer.ComposeThread(detail, _session.Site.BaseUrl);
                WebView.NavigateToString(html);

                if (!string.IsNullOrEmpty(detail.Subject))
                {
                    TitleText.Text = detail.Subject;
                }
                var boardName = string.IsNullOrEmpty(detail.ForumName) ? _session.Site.Name : detail.ForumName;
                SubText.Text = string.Format("{0} · 第 {1}/{2} 页", boardName, detail.Page, detail.PageCount);
            }
            catch (Exception ex)
            {
                ErrorBar.Show("加载失败：" + ex.Message);
            }
            finally
            {
                Busy.IsActive = false;
                UpdateBar();
            }
        }

        private void UpdateBar()
        {
            ReplyButton.IsEnabled = true;
            LoginButton.Visibility = _session.LoggedIn ? Visibility.Collapsed : Visibility.Visible;
            PrevButton.IsEnabled = _detail != null && _page > 1;
            NextButton.IsEnabled = _detail != null && _page < _detail.PageCount;
        }

        private void OnLogin(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(LoginPage), new SiteNavArgs { Host = _session.Host });
        }

        private async void OnScriptNotify(object sender, NotifyEventArgs e)
        {
            var value = e.Value;
            if (string.IsNullOrEmpty(value) || !value.StartsWith("link:", StringComparison.Ordinal))
            {
                return;
            }
            var urlText = value.Substring(5);
            Uri uri;
            if (!Uri.TryCreate(urlText, UriKind.Absolute, out uri))
            {
                return;
            }

            // 站外链接交给系统浏览器
            if (!string.Equals(uri.Host, _session.Api.Host, StringComparison.OrdinalIgnoreCase))
            {
                await Launcher.LaunchUriAsync(uri);
                return;
            }

            // 站内链接：解析 tid / fid，路由到应用内页面
            string tid = null;
            string fid = null;
            string subject = null;
            try
            {
                var query = uri.Query.Length > 0 ? uri.Query.Substring(1) : "";
                var q = new WwwFormUrlDecoder(query);
                foreach (var pair in q)
                {
                    if (pair.Name == "tid")
                    {
                        tid = pair.Value;
                    }
                    else if (pair.Name == "fid")
                    {
                        fid = pair.Value;
                    }
                    else if (pair.Name == "subject")
                    {
                        subject = pair.Value;
                    }
                }
            }
            catch
            {
            }

            var path = uri.AbsolutePath.ToLowerInvariant();
            if (!string.IsNullOrEmpty(tid) && (path.Contains("thread") || path.Contains("viewthread")))
            {
                Nav.Go(typeof(ThreadPage), new ThreadNavArgs { Host = _session.Host, Tid = tid, Subject = subject });
            }
            else if (!string.IsNullOrEmpty(fid))
            {
                Nav.Go(typeof(ThreadsPage), new BoardNavArgs { Host = _session.Host, Fid = fid, Name = "板块" });
            }
            else
            {
                await Launcher.LaunchUriAsync(uri);
            }
        }

        private void OnPrevPage(object sender, RoutedEventArgs e)
        {
            if (_page > 1)
            {
                var ignored = LoadAsync(_page - 1);
            }
        }

        private void OnNextPage(object sender, RoutedEventArgs e)
        {
            if (_detail != null && _page < _detail.PageCount)
            {
                var ignored = LoadAsync(_page + 1);
            }
        }

        private void OnRefresh(object sender, RoutedEventArgs e)
        {
            var ignored = LoadAsync(_page);
        }

        private void OnOpenReply(object sender, RoutedEventArgs e)
        {
            if (!_session.LoggedIn)
            {
                ErrorBar.Show("回复前请先登录（命令栏 → 登录）。");
                return;
            }
            ReplyBox.Text = "";
            ReplyLayer.Visibility = Visibility.Visible;
            var ignored = ReplyBox.Focus(FocusState.Programmatic);
        }

        private void OnDismissReply(object sender, RoutedEventArgs e)
        {
            if (SendBusy.IsActive)
            {
                return;
            }
            ReplyLayer.Visibility = Visibility.Collapsed;
        }

        private async void OnSendReply(object sender, RoutedEventArgs e)
        {
            var message = ReplyBox.Text;
            if (string.IsNullOrWhiteSpace(message))
            {
                ErrorBar.Show("先写点内容再发吧。");
                return;
            }
            SendBusy.IsActive = true;
            try
            {
                var error = await _session.Api.SendReplyAsync(_args.Tid, message.Trim());
                if (error == null)
                {
                    ReplyLayer.Visibility = Visibility.Collapsed;
                    ErrorBar.Show("回复成功。");
                    await LoadAsync(_page);
                }
                else
                {
                    ErrorBar.Show(error);
                }
            }
            catch (Exception ex)
            {
                ErrorBar.Show("回复失败：" + ex.Message);
            }
            finally
            {
                SendBusy.IsActive = false;
            }
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }
    }
}
