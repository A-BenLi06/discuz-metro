using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 帖子详情与原生多块级富文本阅读页（支持动态排版、FlipView 多图相册、系统分享与续读进度记忆）。
    /// </summary>
    public sealed partial class ThreadPage : Page
    {
        private static readonly SolidColorBrush WhiteBrush = new SolidColorBrush(Colors.White);
        private static readonly SolidColorBrush TransparentBrush = new SolidColorBrush(Colors.Transparent);

        private ForumSession _session;
        private ThreadNavArgs _args;
        private ThreadDetail _detail;
        private int _page = 1;
        private int _renderVersion;
        private int _resumeTargetPage;
        private bool _resumePromptChecked;
        private bool _isSaved;
        private bool _syncingPrefs;
        private string _filterAuthor;
        private string _replyDraft = "";
        private readonly List<PostImageInfo> _gallery = new List<PostImageInfo>();
        private readonly Func<bool> _dismissOverlayHandler;

        public ThreadPage()
        {
            InitializeComponent();
            MetroTopNav.Attach(this, "thread");
            PageLayout.Initialize(this, HeaderGrid, PostsScroll);
            BookmarkButton.Label = Strings.Get("AddBookmark");
            _dismissOverlayHandler = DismissActiveOverlay;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            AppShortcuts.RegisterPageActions(
                () => { var ignored = LoadAsync(_page); },
                null,
                () => { if (LightboxLayer.Visibility == Visibility.Visible) StepLightbox(-1); else OnPrevPage(this, null); },
                () => { if (LightboxLayer.Visibility == Visibility.Visible) StepLightbox(1); else OnNextPage(this, null); });
            AppShortcuts.PushOverlay(_dismissOverlayHandler);
            ReadingPrefs.Changed += OnReadingPrefsChanged;
            try { DataTransferManager.GetForCurrentView().DataRequested += OnShareDataRequested; }
            catch { }

            var pane = InputPane.GetForCurrentView();
            pane.Showing += OnInputPaneShowing;
            pane.Hiding += OnInputPaneHiding;

            ErrorBar.FlushPending();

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

            SiteAccentBar.Fill = _session.ColorBrush;

            if (_detail == null || _detail.Tid != _args.Tid)
            {
                TitleText.Text = string.IsNullOrEmpty(_args.Subject) ? "帖子" : _args.Subject;
                SubText.Text = _session.Site.Name;
                _filterAuthor = null;
                _replyDraft = "";
                _resumePromptChecked = false;
                _resumeTargetPage = 0;
                ResumeBar.Visibility = Visibility.Collapsed;
                var ignored = LoadAsync(1);
            }
            else
            {
                UpdateBar();
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            var pane = InputPane.GetForCurrentView();
            pane.Showing -= OnInputPaneShowing;
            pane.Hiding -= OnInputPaneHiding;
            ReadingPrefs.Changed -= OnReadingPrefsChanged;
            try { DataTransferManager.GetForCurrentView().DataRequested -= OnShareDataRequested; }
            catch { }
            AppShortcuts.PopOverlay(_dismissOverlayHandler);
            AppShortcuts.ClearPageActions();
            base.OnNavigatedFrom(e);
        }

        private void OnInputPaneShowing(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            if (ReplyLayer.Visibility == Visibility.Visible)
            {
                ReplySheet.Margin = new Thickness(0, 0, 0, args.OccludedRect.Height);
            }
        }

        private void OnInputPaneHiding(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            ReplySheet.Margin = new Thickness(0);
        }

        private void OnPageSizeChanged(object sender, SizeChangedEventArgs e)
        {
            bool compact = e.NewSize.Width < 760;
            if (compact)
            {
                Grid.SetRow(HeaderActionsScroll, 1);
                Grid.SetColumn(HeaderActionsScroll, 1);
                Grid.SetColumnSpan(HeaderActionsScroll, 2);
                HeaderActionsScroll.Margin = new Thickness(0, 10, 0, 0);
            }
            else
            {
                Grid.SetRow(HeaderActionsScroll, 0);
                Grid.SetColumn(HeaderActionsScroll, 2);
                Grid.SetColumnSpan(HeaderActionsScroll, 1);
                HeaderActionsScroll.Margin = new Thickness(12, 4, 0, 0);
            }
        }

        private async Task LoadAsync(int page)
        {
            if (Busy.IsActive) return;
            Busy.IsActive = true;
            SystemTray.SetProgress(true, "正在读取帖子…");
            if (_detail == null)
            {
                LoadingPanel.Visibility = Visibility.Visible;
                ErrorPanel.Visibility = Visibility.Collapsed;
                PostsScroll.Visibility = Visibility.Collapsed;
            }
            try
            {
                var detail = await _session.Api.GetThreadAsync(_args.Tid, page, 0);
                _detail = detail;
                _page = page;

                LoadingPanel.Visibility = Visibility.Collapsed;
                ErrorPanel.Visibility = Visibility.Collapsed;
                PostsScroll.Visibility = Visibility.Visible;
                FooterNav.Visibility = Visibility.Visible;

                if (page > 1)
                {
                    ResumeBar.Visibility = Visibility.Collapsed;
                }
                if (detail.PageCount > 1)
                {
                    if (page == 1 && !_resumePromptChecked)
                    {
                        _resumePromptChecked = true;
                        int saved = ReadingHistory.GetPage(_args.Host, _args.Tid);
                        if (saved > 1 && saved <= detail.PageCount)
                        {
                            _resumeTargetPage = saved;
                            ResumeBarText.Text = string.Format("上次读到第 {0} 页（共 {1} 页）", saved, detail.PageCount);
                            ResumeBar.Visibility = Visibility.Visible;
                        }
                    }
                    else
                    {
                        ReadingHistory.SavePage(_args.Host, _args.Tid, page);
                    }
                }

                ApplyPostFilter(true);

                _isSaved = (await BookmarkStore.ListAsync()).Any(b => b.Host == _session.Site.Id && b.Tid == _args.Tid);
                UpdateBookmarkUi();

                if (!string.IsNullOrEmpty(detail.Subject))
                {
                    TitleText.Text = detail.Subject;
                }
                var boardName = string.IsNullOrEmpty(detail.ForumName) ? _session.Site.Name : detail.ForumName;
                var stats = new List<string> { boardName };
                if (detail.Replies > 0) stats.Add("回复 " + NumFmt.Compact(detail.Replies));
                if (detail.Views > 0) stats.Add("查看 " + NumFmt.Compact(detail.Views));
                stats.Add(string.Format("第 {0}/{1} 页", detail.Page, detail.PageCount));
                SubText.Text = string.Join(" · ", stats);
            }
            catch (Exception ex)
            {
                LoadingPanel.Visibility = Visibility.Collapsed;
                if (_detail == null)
                {
                    PostsScroll.Visibility = Visibility.Collapsed;
                    ErrorText.Text = ex.Message;
                    ErrorLoginButton.Visibility = _session.LoggedIn ? Visibility.Collapsed : Visibility.Visible;
                    ErrorPanel.Visibility = Visibility.Visible;
                }
                else
                {
                    ErrorBar.ShowError(ex.Message);
                }
            }
            finally
            {
                Busy.IsActive = false;
                SystemTray.SetProgress(false);
                UpdateBar();
            }
        }

        private void ApplyPostFilter(bool scrollTop)
        {
            if (_detail == null) return;
            IEnumerable<PostItem> source = _detail.Posts;
            if (!string.IsNullOrEmpty(_filterAuthor))
            {
                source = source.Where(p => p.Author == _filterAuthor || (_filterAuthor == "@OP" && p.IsOp));
                FilterBarText.Text = _filterAuthor == "@OP" ? "当前只看楼主发言" : string.Format("当前只看 {0} 的发言", _filterAuthor);
                FilterBar.Visibility = Visibility.Visible;
            }
            else
            {
                FilterBar.Visibility = Visibility.Collapsed;
            }

            var list = source.ToList();
            RebuildGallery(list);
            Posts.ItemsSource = list;
            if (scrollTop)
            {
                PostsScroll.ChangeView(null, 0, null, true);
            }
            UpdateFilterUi();
        }

        private void RebuildGallery(IList<PostItem> posts)
        {
            _gallery.Clear();
            if (_session == null || posts == null) return;
            var root = new Uri(_session.Site.BaseUrl + "/");
            foreach (var post in posts)
            {
                var caption = string.Format("#{0} {1}", post.Floor, post.Author);
                _gallery.AddRange(PostBody.ExtractImages(post.Html, root, caption));
            }
        }

        private void UpdateBookmarkUi()
        {
            var accent = MetroColors.Accent;
            BookmarkButton.Label = Strings.Get(_isSaved ? "RemoveBookmark" : "AddBookmark");
            BookmarkButton.IsEnabled = _detail != null;
            BookmarkHeaderButton.IsEnabled = _detail != null;
            BookmarkHeaderIcon.Symbol = _isSaved ? Symbol.SolidStar : Symbol.OutlineStar;
            BookmarkHeaderButton.Background = _isSaved ? accent : TransparentBrush;
            BookmarkHeaderButton.BorderBrush = _isSaved ? accent : WhiteBrush;
            BookmarkHeaderLabel.Text = _isSaved ? "已藏" : "收藏";
        }

        private void UpdateFilterUi()
        {
            var accent = MetroColors.Accent;
            bool opOnly = _filterAuthor == "@OP";
            OpOnlyHeaderButton.Background = opOnly ? accent : TransparentBrush;
            OpOnlyHeaderButton.BorderBrush = opOnly ? accent : WhiteBrush;
            OpOnlyHeaderLabel.Text = opOnly ? "全楼" : "楼主";
            OpOnlyCommand.Label = opOnly ? "显示全部楼层" : "只看楼主";
        }

        private void UpdateBar()
        {
            bool ready = _detail != null;
            bool loggedIn = _session != null && _session.LoggedIn;
            ReplyButton.IsEnabled = ready;
            ReplyHeaderButton.IsEnabled = ready;
            OpOnlyHeaderButton.IsEnabled = ready;
            ShareHeaderButton.IsEnabled = ready;
            ShareCommand.IsEnabled = ready;
            BookmarkButton.IsEnabled = ready;
            BookmarkHeaderButton.IsEnabled = ready;
            LoginButton.Visibility = loggedIn ? Visibility.Collapsed : Visibility.Visible;

            bool canPrev = ready && _page > 1;
            bool canNext = ready && _page < _detail.PageCount;
            PrevButton.IsEnabled = canPrev;
            FooterPrevButton.IsEnabled = canPrev;
            NextButton.IsEnabled = canNext;
            FooterNextButton.IsEnabled = canNext;

            if (ready)
            {
                FooterPageButton.Content = string.Format("第 {0} / {1} 页 ▾", _detail.Page, _detail.PageCount);
            }
            UpdateFilterUi();
        }

        private void OnLogin(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(LoginPage), new SiteNavArgs
            {
                Host = _session.Host,
                ReturnOnSuccess = true,
                Hint = string.Format("登录「{0}」后即可继续阅读或参与回复。", _session.Site.Name)
            });
        }

        private void OnBodyLoaded(object sender, RoutedEventArgs e)
        {
            var panel = (Panel)sender;
            RenderBody(panel, panel.DataContext as PostItem);
        }

        private void OnBodyChanged(FrameworkElement sender, DataContextChangedEventArgs args)
        {
            RenderBody((Panel)sender, args.NewValue as PostItem);
        }

        private void RenderBody(Panel panel, PostItem post)
        {
            if (_session == null || post == null) return;
            string renderKey = _renderVersion + "|" + post.Pid + "|" + post.Floor;
            if (panel.Tag as string == renderKey) return;
            panel.Tag = renderKey;
            PostBody.Render(panel, post.Html, new Uri(_session.Site.BaseUrl + "/"), OpenLink, OpenImageLightbox);
        }

        private void OnReadingPrefsChanged(object sender, EventArgs e)
        {
            SyncReadingFlyout();
            if (_detail == null) return;
            _renderVersion++;
            double offset = PostsScroll.VerticalOffset;
            var current = Posts.ItemsSource;
            Posts.ItemsSource = null;
            Posts.ItemsSource = current;
            var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
            {
                PostsScroll.ChangeView(null, offset, null, true);
            });
        }

        private void OnOpenReadingPrefs(object sender, RoutedEventArgs e)
        {
            SyncReadingFlyout();
            FlyoutBase.ShowAttachedFlyout(FontHeaderButton);
        }

        private void SyncReadingFlyout()
        {
            _syncingPrefs = true;
            try
            {
                double sz = ReadingPrefs.BodyFontSize;
                SetOptionStyle(Size14Btn, Math.Abs(sz - 14.0) < 0.1);
                SetOptionStyle(Size16Btn, Math.Abs(sz - 16.0) < 0.1);
                SetOptionStyle(Size18Btn, Math.Abs(sz - 18.0) < 0.1);
                SetOptionStyle(Size20Btn, Math.Abs(sz - 20.0) < 0.1);

                int line = ReadingPrefs.LineSpacingMode;
                SetOptionStyle(Line0Btn, line == 0);
                SetOptionStyle(Line1Btn, line == 1);
                SetOptionStyle(Line2Btn, line == 2);

                NoImageToggle.IsOn = ReadingPrefs.NoImageMode;
            }
            finally
            {
                _syncingPrefs = false;
            }
        }

        private static void SetOptionStyle(Button btn, bool active)
        {
            btn.Background = active ? MetroColors.Accent : MetroColors.NeutralTile;
        }

        private void OnSize14(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 14.0; }
        private void OnSize16(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 16.0; }
        private void OnSize18(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 18.0; }
        private void OnSize20(object sender, RoutedEventArgs e) { ReadingPrefs.BodyFontSize = 20.0; }
        private void OnLine0(object sender, RoutedEventArgs e) { ReadingPrefs.LineSpacingMode = 0; }
        private void OnLine1(object sender, RoutedEventArgs e) { ReadingPrefs.LineSpacingMode = 1; }
        private void OnLine2(object sender, RoutedEventArgs e) { ReadingPrefs.LineSpacingMode = 2; }

        private void OnNoImageToggled(object sender, RoutedEventArgs e)
        {
            if (_syncingPrefs) return;
            ReadingPrefs.NoImageMode = NoImageToggle.IsOn;
        }

        private void OnResumePage(object sender, RoutedEventArgs e)
        {
            ResumeBar.Visibility = Visibility.Collapsed;
            if (_detail != null && _resumeTargetPage > 1 && _resumeTargetPage <= _detail.PageCount)
            {
                var ignored = LoadAsync(_resumeTargetPage);
            }
        }

        private void OnDismissResumeBar(object sender, RoutedEventArgs e)
        {
            ResumeBar.Visibility = Visibility.Collapsed;
        }

        private void OnShare(object sender, RoutedEventArgs e)
        {
            if (_detail == null) return;
            try { DataTransferManager.ShowShareUI(); }
            catch (Exception ex) { ErrorBar.ShowError("无法调出系统分享：" + ex.Message); }
        }

        private void OnShareDataRequested(DataTransferManager sender, DataRequestedEventArgs args)
        {
            if (_session == null || _args == null) return;
            var title = _detail != null && !string.IsNullOrEmpty(_detail.Subject) ? _detail.Subject : TitleText.Text;
            var baseUrl = _session.Site.BaseUrl.TrimEnd('/');
            var url = _session.Site.Engine == ForumEngine.Discourse
                ? string.Format("{0}/t/{1}", baseUrl, _args.Tid)
                : string.Format("{0}/forum.php?mod=viewthread&tid={1}", baseUrl, _args.Tid);

            var dp = args.Request.Data;
            dp.Properties.Title = title ?? "分享主题";
            dp.Properties.Description = _session.Site.Name;
            Uri link;
            if (Uri.TryCreate(url, UriKind.Absolute, out link))
            {
                dp.SetWebLink(link);
            }

            string excerpt = "";
            if (_detail != null && _detail.Posts.Count > 0)
            {
                var plain = PostBody.ExtractPlainText(_detail.Posts[0].Html);
                excerpt = plain.Length > 180 ? plain.Substring(0, 180) + "…" : plain;
            }
            var bodyText = string.IsNullOrEmpty(excerpt)
                ? string.Format("{0}\n{1}", title, url)
                : string.Format("{0}\n{1}\n\n{2}", title, url, excerpt);
            dp.SetText(bodyText);
        }

        private void OpenImageLightbox(Uri imageUri, Uri fallbackLink)
        {
            int idx = -1;
            for (int i = 0; i < _gallery.Count; i++)
            {
                if (_gallery[i].FullUri == imageUri || _gallery[i].DisplayUri == imageUri)
                {
                    idx = i;
                    break;
                }
            }

            IList<PostImageInfo> source = _gallery;
            if (idx < 0)
            {
                source = new List<PostImageInfo>
                {
                    new PostImageInfo
                    {
                        DisplayUri = imageUri,
                        FullUri = imageUri,
                        FallbackLink = fallbackLink ?? imageUri,
                        Caption = TitleText.Text
                    }
                };
                idx = 0;
            }

            LightboxFlipView.ItemsSource = source;
            LightboxFlipView.SelectedIndex = idx;
            LightboxLayer.Visibility = Visibility.Visible;
            UpdateLightboxHeader();
        }

        private void UpdateLightboxHeader()
        {
            var items = LightboxFlipView.ItemsSource as IList<PostImageInfo>;
            int idx = LightboxFlipView.SelectedIndex;
            if (items == null || items.Count == 0 || idx < 0 || idx >= items.Count)
            {
                LightboxTitle.Text = "图片预览";
                return;
            }
            var cur = items[idx];
            var cap = string.IsNullOrEmpty(cur.Caption) ? "" : " · " + cur.Caption;
            LightboxTitle.Text = string.Format("{0} / {1}{2}", idx + 1, items.Count, cap);
        }

        private void StepLightbox(int delta)
        {
            var items = LightboxFlipView.ItemsSource as IList<PostImageInfo>;
            if (items == null || items.Count == 0) return;
            int next = LightboxFlipView.SelectedIndex + delta;
            if (next >= 0 && next < items.Count)
            {
                LightboxFlipView.SelectedIndex = next;
            }
        }

        private void OnLightboxSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateLightboxHeader();
        }

        private void OnGalleryImageOpened(object sender, RoutedEventArgs e)
        {
            SetGalleryItemState(sender as Image, false, false);
        }

        private void OnGalleryImageFailed(object sender, ExceptionRoutedEventArgs e)
        {
            SetGalleryItemState(sender as Image, false, true);
        }

        private static void SetGalleryItemState(Image img, bool loading, bool failed)
        {
            if (img == null) return;
            var sv = VisualTreeHelper.GetParent(img) as ScrollViewer;
            var grid = sv != null ? VisualTreeHelper.GetParent(sv) as Grid : null;
            if (grid == null) return;
            foreach (var child in grid.Children)
            {
                var ring = child as ProgressRing;
                if (ring != null)
                {
                    ring.IsActive = loading;
                    ring.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
                }
                var tb = child as TextBlock;
                if (tb != null)
                {
                    tb.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        private void OnCloseLightbox(object sender, RoutedEventArgs e)
        {
            LightboxLayer.Visibility = Visibility.Collapsed;
            LightboxFlipView.ItemsSource = null;
        }

        private void OnLightboxBackgroundTap(object sender, TappedRoutedEventArgs e)
        {
            if (!(e.OriginalSource is Image))
            {
                OnCloseLightbox(sender, e);
            }
        }

        private async void OnLightboxOpenExternal(object sender, RoutedEventArgs e)
        {
            var cur = LightboxFlipView.SelectedItem as PostImageInfo;
            var target = cur != null ? (cur.FallbackLink ?? cur.FullUri) : null;
            if (target != null)
            {
                await Launcher.LaunchUriAsync(target);
            }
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
            catch (Exception ex)
            {
                ErrorBar.ShowError(ex.Message);
            }
        }

        private void OnPostMenuClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as FrameworkElement;
            var post = btn != null ? btn.Tag as PostItem : null;
            if (post == null) return;

            var flyout = new MenuFlyout();

            var replyItem = new MenuFlyoutItem { Text = string.Format("回复 #{0} {1}", post.Floor, post.Author) };
            replyItem.Click += (s, args) => OpenReplyWithQuote(post);
            flyout.Items.Add(replyItem);

            var filterItem = new MenuFlyoutItem
            {
                Text = _filterAuthor == post.Author ? "显示全部楼层" : string.Format("仅看 {0}", post.Author)
            };
            filterItem.Click += (s, args) =>
            {
                _filterAuthor = _filterAuthor == post.Author ? null : post.Author;
                ApplyPostFilter(true);
            };
            flyout.Items.Add(filterItem);

#if WINDOWS_APP
            var copyItem = new MenuFlyoutItem { Text = "复制楼层正文" };
            copyItem.Click += (s, args) =>
            {
                var plain = PostBody.ExtractPlainText(post.Html);
                var dp = new global::Windows.ApplicationModel.DataTransfer.DataPackage();
                dp.SetText(plain);
                global::Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dp);
                ErrorBar.ShowSuccess("已复制楼层文本到剪贴板。");
            };
            flyout.Items.Add(copyItem);
#endif

            flyout.ShowAt(btn);
        }

        private void OnToggleOpOnly(object sender, RoutedEventArgs e)
        {
            if (_detail == null) return;
            _filterAuthor = _filterAuthor == "@OP" ? null : "@OP";
            ApplyPostFilter(true);
        }

        private void OnClearAuthorFilter(object sender, RoutedEventArgs e)
        {
            _filterAuthor = null;
            ApplyPostFilter(true);
        }

        private async void OnBookmark(object sender, RoutedEventArgs e)
        {
            if (_detail == null || !BookmarkHeaderButton.IsEnabled) return;
            BookmarkButton.IsEnabled = false;
            BookmarkHeaderButton.IsEnabled = false;
            try
            {
                _isSaved = await BookmarkStore.ToggleAsync(_session.Site.Id, _args.Tid, TitleText.Text);
                UpdateBookmarkUi();
                var ignored = AppState.Overview.RefreshCountsAsync();
                ErrorBar.ShowSuccess(_isSaved ? "已添加到我的收藏。" : "已从收藏中移除。");
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError(ex.Message);
            }
            finally
            {
                BookmarkButton.IsEnabled = true;
                BookmarkHeaderButton.IsEnabled = true;
            }
        }

        private void OnPrevPage(object sender, RoutedEventArgs e)
        {
            if (_detail != null && _page > 1)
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

        private void OnOpenPageJump(object sender, RoutedEventArgs e)
        {
            if (_detail == null) return;
            JumpPageBox.Text = _page.ToString();
            FlyoutBase.ShowAttachedFlyout((FrameworkElement)sender);
            var ignored = JumpPageBox.Focus(FocusState.Programmatic);
        }

        private void OnJumpBoxKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                OnJumpConfirm(sender, e);
            }
        }

        private void OnJumpConfirm(object sender, RoutedEventArgs e)
        {
            int target;
            if (_detail != null && int.TryParse(JumpPageBox.Text.Trim(), out target))
            {
                target = Math.Max(1, Math.Min(_detail.PageCount, target));
                JumpFlyout.Hide();
                if (target != _page)
                {
                    var ignored = LoadAsync(target);
                }
            }
            else
            {
                ErrorBar.ShowError("请输入有效页码。");
            }
        }

        private void OnFirstPage(object sender, RoutedEventArgs e)
        {
            JumpFlyout.Hide();
            if (_page != 1)
            {
                var ignored = LoadAsync(1);
            }
        }

        private void OnLastPage(object sender, RoutedEventArgs e)
        {
            JumpFlyout.Hide();
            if (_detail != null && _page != _detail.PageCount)
            {
                var ignored = LoadAsync(_detail.PageCount);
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
                Nav.Go(typeof(LoginPage), new SiteNavArgs
                {
                    Host = _session.Host,
                    ReturnOnSuccess = true,
                    Hint = string.Format("登录「{0}」后即可回复主题。", _session.Site.Name)
                });
                return;
            }
            ReplyTitle.Text = "回复主题";
            ReplyBox.Text = _replyDraft;
            ReplyLayer.Visibility = Visibility.Visible;
            var ignored = ReplyBox.Focus(FocusState.Programmatic);
        }

        private void OpenReplyWithQuote(PostItem post)
        {
            if (!_session.LoggedIn)
            {
                Nav.Go(typeof(LoginPage), new SiteNavArgs
                {
                    Host = _session.Host,
                    ReturnOnSuccess = true,
                    Hint = string.Format("登录「{0}」后即可回复楼层。", _session.Site.Name)
                });
                return;
            }
            var quote = string.Format("回复 #{0} @{1}：\n", post.Floor, post.Author);
            ReplyTitle.Text = string.Format("回复 #{0} {1}", post.Floor, post.Author);
            ReplyBox.Text = string.IsNullOrWhiteSpace(_replyDraft) ? quote : _replyDraft;
            ReplyBox.SelectionStart = ReplyBox.Text.Length;
            ReplyLayer.Visibility = Visibility.Visible;
            var ignored = ReplyBox.Focus(FocusState.Programmatic);
        }

        private void OnDismissReply(object sender, RoutedEventArgs e)
        {
            if (SendBusy.IsActive) return;
            _replyDraft = ReplyBox.Text;
            ReplyLayer.Visibility = Visibility.Collapsed;
            ReplySheet.Margin = new Thickness(0);
        }

        private bool DismissActiveOverlay()
        {
            if (LightboxLayer.Visibility == Visibility.Visible)
            {
                OnCloseLightbox(this, null);
                return true;
            }
            if (ReplyLayer.Visibility == Visibility.Visible)
            {
                if (!SendBusy.IsActive)
                {
                    OnDismissReply(this, null);
                }
                return true;
            }
            return false;
        }

        private void OnReplyBoxKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                var ctrl = (Window.Current.CoreWindow.GetKeyState(VirtualKey.Control) & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;
                if (ctrl)
                {
                    e.Handled = true;
                    OnSendReply(sender, e);
                }
            }
        }

        private async void OnSendReply(object sender, RoutedEventArgs e)
        {
            if (SendBusy.IsActive) return;
            var message = ReplyBox.Text;
            if (string.IsNullOrWhiteSpace(message))
            {
                ErrorBar.ShowError("先写点内容再发吧。");
                return;
            }
            SendBusy.IsActive = true;
            try
            {
                var error = await _session.Api.SendReplyAsync(_args.Tid, message.Trim());
                if (error == null)
                {
                    _replyDraft = "";
                    ReplyBox.Text = "";
                    ReplyLayer.Visibility = Visibility.Collapsed;
                    ReplySheet.Margin = new Thickness(0);
                    ErrorBar.ShowSuccess("回复成功。");
                    await LoadAsync(_detail != null ? Math.Max(_page, _detail.PageCount) : _page);
                }
                else
                {
                    ErrorBar.ShowError(error);
                }
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError("回复失败：" + ex.Message);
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
