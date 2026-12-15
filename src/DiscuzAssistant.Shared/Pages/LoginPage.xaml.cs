using System;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.System;
using Windows.UI.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 登录页：论坛账号登录 / 用户信息 / 退出。
    /// Discuz 使用系统 Cookie 容器，Discourse 使用用户授权。
    /// </summary>
    public sealed partial class LoginPage : Page
    {
        private ForumSession _session;
        private SiteNavArgs _args;
        private DiscourseAuthorization _authorization;

        public LoginPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this, HeaderGrid, ContentScroll);
#if WINDOWS_APP
            PasteButton.Visibility = Visibility.Visible;
#endif
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _args = e.Parameter as SiteNavArgs;
            _session = _args != null ? AppState.Find(_args.Host) : null;
            if (_session == null)
            {
                Nav.Back();
                return;
            }
            TitleText.Text = "账号 · " + _session.Site.Name;
            HostText.Text = _session.Site.BaseUrl;
            SiteIconBox.FallbackBrush = _session.ColorBrush;
            SiteIconBox.FallbackText = _session.Initial;
            SiteIconBox.IconUrl = _session.SiteIconUrl;
            if (!string.IsNullOrWhiteSpace(_args.Hint))
            {
                HintText.Text = _args.Hint;
                HintBanner.Visibility = Visibility.Visible;
            }
            else
            {
                HintBanner.Visibility = Visibility.Collapsed;
            }
            RefreshUi();
        }

        private void RefreshUi()
        {
            var p = _session.Profile;
            var loggedIn = _session.LoggedIn && p != null;
            ProfileCard.Visibility = loggedIn ? Visibility.Visible : Visibility.Collapsed;
            bool discourse = _session.Api is DiscourseApi;
            LoginForm.Visibility = !loggedIn && !discourse ? Visibility.Visible : Visibility.Collapsed;
            DiscourseForm.Visibility = !loggedIn && discourse ? Visibility.Visible : Visibility.Collapsed;

            if (loggedIn)
            {
                AvatarText.Text = string.IsNullOrEmpty(p.Username) ? "?" : p.Username.Substring(0, 1).ToUpperInvariant();
                UserNameText.Text = p.Username;
                UserGroupText.Text = string.IsNullOrEmpty(p.GroupTitle) ? "UID " + p.Uid : p.GroupTitle + " · UID " + p.Uid;
                if (discourse || (string.IsNullOrEmpty(p.Credits) && string.IsNullOrEmpty(p.Posts)))
                {
                    UserStatsText.Text = discourse ? "Discourse 授权会话有效" : "Discuz! 账号会话有效";
                }
                else
                {
                    UserStatsText.Text = "积分 " + (p.Credits ?? "-") + " · 帖子 " + (p.Posts ?? "-");
                }
            }
        }

        private async void OnLogin(object sender, RoutedEventArgs e)
        {
            var user = UserBox.Text;
            var pass = PassBox.Password;
            if (string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(pass))
            {
                ErrorBar.ShowError("请输入用户名和密码。");
                return;
            }
            if (LoginBusy.IsActive)
            {
                return;
            }

            LoginBusy.IsActive = true;
            LoginButton.IsEnabled = false;
            try
            {
                var questionId = QuestionBox.SelectedIndex > 0 ? QuestionBox.SelectedIndex.ToString() : "0";
                var answer = QuestionBox.SelectedIndex > 0 ? AnswerBox.Text : "";
                var result = await ((IDiscuzApi)_session.Api).LoginAsync(user.Trim(), pass, questionId, answer);

                if (result.Succeed)
                {
                    _session.SetProfile(result.Profile);
                    _session.BoardsDirty = true;
                    await SiteCache.ClearAsync(_session.Host);
                    var ignored = _session.LoadAsync(true);
                    PassBox.Password = "";

                    if (_args != null && _args.ReturnOnSuccess)
                    {
                        Banner.Queue("登录成功：" + _session.LoggedInText, BannerKind.Success);
                        Nav.Back();
                        return;
                    }
                    RefreshUi();
                    ErrorBar.ShowSuccess("登录成功：" + _session.LoggedInText);
                }
                else
                {
                    ErrorBar.ShowError(result.Message);
                }
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError("登录失败：" + ex.Message);
            }
            finally
            {
                LoginBusy.IsActive = false;
                LoginButton.IsEnabled = true;
            }
        }

        private void OnDiscuzKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                OnLogin(sender, e);
            }
        }

        private async void OnAuthorize(object sender, RoutedEventArgs e)
        {
            try
            {
                _authorization = new DiscourseAuthorization(_session.Site.BaseUrl);
                Payload.Text = "";
                bool launched = await global::Windows.System.Launcher.LaunchUriAsync(_authorization.RequestUri);
                FinishButton.IsEnabled = launched && !string.IsNullOrWhiteSpace(Payload.Text);
                if (!launched) ErrorBar.ShowError(Strings.Get("BrowserUnavailable"));
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError(ex.Message);
            }
        }

        private void OnPayloadChanged(object sender, TextChangedEventArgs e)
        {
            FinishButton.IsEnabled = _authorization != null && !string.IsNullOrWhiteSpace(Payload.Text);
        }

        private async void OnPastePayload(object sender, RoutedEventArgs e)
        {
#if WINDOWS_APP
            try
            {
                var content = global::Windows.ApplicationModel.DataTransfer.Clipboard.GetContent();
                if (content != null && content.Contains(global::Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text))
                {
                    Payload.Text = await content.GetTextAsync();
                }
                else
                {
                    ErrorBar.ShowInfo("剪贴板中没有文本内容。");
                }
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError(ex.Message);
            }
#else
            await System.Threading.Tasks.Task.FromResult(0);
#endif
        }

        private async void OnFinishAuthorization(object sender, RoutedEventArgs e)
        {
            if (_authorization == null || AuthBusy.IsActive) return;
            AuthBusy.IsActive = true;
            FinishButton.IsEnabled = false;
            try
            {
                var key = _authorization.ReadResponse(Payload.Text);
                _session.SetProfile(await ((DiscourseApi)_session.Api).LoginAsync(key));
                _session.BoardsDirty = true;
                await SiteCache.ClearAsync(_session.Host);
                var ignored = _session.LoadAsync(true);
                _authorization = null;
                Payload.Text = "";

                if (_args != null && _args.ReturnOnSuccess)
                {
                    Banner.Queue("授权成功：" + _session.LoggedInText, BannerKind.Success);
                    Nav.Back();
                    return;
                }
                RefreshUi();
                ErrorBar.ShowSuccess("登录成功：" + _session.LoggedInText);
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError(ex.Message);
            }
            finally
            {
                AuthBusy.IsActive = false;
                FinishButton.IsEnabled = _authorization != null && !string.IsNullOrWhiteSpace(Payload.Text);
            }
        }

        private async void OnLogout(object sender, RoutedEventArgs e)
        {
            var dialog = new MessageDialog(
                string.Format("确定退出「{0}」的当前账号吗？", _session.Site.Name),
                "退出登录");
            dialog.Commands.Add(new UICommand("退出登录"));
            dialog.Commands.Add(new UICommand("取消"));
            dialog.DefaultCommandIndex = 1;
            dialog.CancelCommandIndex = 1;
            var choice = await dialog.ShowAsync();
            if (choice.Label != "退出登录")
            {
                return;
            }

            try
            {
                await _session.Api.LogoutAsync();
            }
            catch
            {
            }
            _session.ClearProfile();
            _session.BoardsDirty = true;
            await SiteCache.ClearAsync(_session.Host);
            await _session.LoadAsync(true);
            RefreshUi();
            ErrorBar.ShowInfo("已退出登录。");
        }

        private void OnQuestionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (AnswerBox != null)
            {
                AnswerBox.Visibility = QuestionBox.SelectedIndex > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }
    }
}
