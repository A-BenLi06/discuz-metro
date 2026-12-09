using System;
using System.Threading.Tasks;
using System.Linq;
using System.Text.RegularExpressions;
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
    /// 帖子详情与原生富文本楼层。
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
            PageLayout.Initialize(this, HeaderGrid, ContentRoot);
            BookmarkButton.Label = Strings.Get("AddBookmark");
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
            if (Busy.IsActive) return;
            Busy.IsActive = true;
            try
            {
                var detail = await _session.Api.GetThreadAsync(_args.Tid, page, 0);
                _detail = detail;
                _page = page;

                Posts.ItemsSource = detail.Posts;
                if (detail.Posts.Count > 0) Posts.ScrollIntoView(detail.Posts[0]);
                var saved = (await BookmarkStore.ListAsync()).Any(b => b.Host == _session.Site.Id && b.Tid == _args.Tid);
                BookmarkButton.Label = Strings.Get(saved ? "RemoveBookmark" : "AddBookmark");
                BookmarkButton.IsEnabled = true;

                if (!string.IsNullOrEmpty(detail.Subject))
                {
                    TitleText.Text = detail.Subject;
                }
                var boardName = string.IsNullOrEmpty(detail.ForumName) ? _session.Site.Name : detail.ForumName;
                SubText.Text = string.Format("{0} · 第 {1}/{2} 页", boardName, detail.Page, detail.PageCount);
            }
            catch (Exception ex)
            {
                SubText.Text = ex.Message;
                ErrorBar.Show(ex.Message);
            }
            finally
            {
                Busy.IsActive = false;
                UpdateBar();
            }
        }

        private void UpdateBar()
        {
            ReplyButton.IsEnabled = _detail != null;
            LoginButton.Visibility = _session.LoggedIn ? Visibility.Collapsed : Visibility.Visible;
            PrevButton.IsEnabled = _detail != null && _page > 1;
            NextButton.IsEnabled = _detail != null && _page < _detail.PageCount;
        }

        private void OnLogin(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(LoginPage), new SiteNavArgs { Host = _session.Host });
        }

        private void OnBodyLoaded(object sender, RoutedEventArgs e)
        {
            var body = (RichTextBlock)sender;
            RenderBody(body, body.DataContext as PostItem);
        }

        private void OnBodyChanged(FrameworkElement sender, DataContextChangedEventArgs args)
        {
            RenderBody((RichTextBlock)sender, args.NewValue as PostItem);
        }

        private void RenderBody(RichTextBlock body, PostItem post)
        {
            if (_session == null || post == null || ReferenceEquals(body.Tag, post)) return;
            body.Tag = post;
            PostBody.Render(body, post.Html, new Uri(_session.Site.BaseUrl + "/"), OpenLink);
        }

        private async void OpenLink(Uri uri)
        {
            try
            {
                var root = new Uri(_session.Site.BaseUrl + "/");
                if (root.IsBaseOf(uri))
                {
                    var path = root.MakeRelativeUri(uri).ToString().Split('?')[0];
                    var topic = _session.Site.Engine == ForumEngine.Discourse
                        ? Regex.Match(path, @"^t/(?:[^/\d][^/]*/)?(\d+)(?:/|$)")
                        : Regex.Match(path, @"^thread-(\d+)-");
                    string tid = topic.Success ? topic.Groups[1].Value : null;
                    string fid = null;
                    if (_session.Site.Engine == ForumEngine.Discuz && path == "forum.php" && uri.Query.Length > 1)
                    {
                        foreach (var pair in new WwwFormUrlDecoder(uri.Query.Substring(1)))
                        {
                            if (pair.Name == "tid") tid = pair.Value;
                            if (pair.Name == "fid") fid = pair.Value;
                        }
                    }
                    if (tid != null)
                    {
                        Nav.Go(typeof(ThreadPage), new ThreadNavArgs { Host = _session.Host, Tid = tid });
                        return;
                    }
                    if (fid != null)
                    {
                        Nav.Go(typeof(ThreadsPage), new BoardNavArgs { Host = _session.Host, Fid = fid });
                        return;
                    }
                }
                await Launcher.LaunchUriAsync(uri);
            }
            catch (Exception ex) { ErrorBar.Show(ex.Message); }
        }

        private async void OnBookmark(object sender, RoutedEventArgs e)
        {
            if (_detail == null || !BookmarkButton.IsEnabled) return;
            BookmarkButton.IsEnabled = false;
            try
            {
                var saved = await BookmarkStore.ToggleAsync(_session.Site.Id, _args.Tid, TitleText.Text);
                BookmarkButton.Label = Strings.Get(saved ? "RemoveBookmark" : "AddBookmark");
            }
            catch (Exception ex) { ErrorBar.Show(ex.Message); }
            finally { BookmarkButton.IsEnabled = true; }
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
            if (SendBusy.IsActive) return;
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
