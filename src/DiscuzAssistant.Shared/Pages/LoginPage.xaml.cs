using System;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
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
        private DiscourseAuthorization _authorization;

        public LoginPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this, HeaderGrid, ContentScroll);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            var args = e.Parameter as SiteNavArgs;
            _session = args != null ? AppState.Find(args.Host) : null;
            if (_session == null)
            {
                Nav.Back();
                return;
            }
            TitleText.Text = "账号 · " + _session.Site.Name;
            HostText.Text = _session.Site.BaseUrl;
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
                UserStatsText.Text = "积分 " + (p.Credits ?? "-") + " · 帖子 " + (p.Posts ?? "-");
            }
        }

        private async void OnLogin(object sender, RoutedEventArgs e)
        {
            var user = UserBox.Text;
            var pass = PassBox.Password;
            if (string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(pass))
            {
                ErrorBar.Show("请输入用户名和密码。");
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
                    await SiteCache.ClearAsync(_session.Host);
                    RefreshUi();
                    PassBox.Password = "";
                    ErrorBar.Show("登录成功：" + _session.LoggedInText);
                }
                else
                {
                    ErrorBar.Show(result.Message);
                }
            }
            catch (Exception ex)
            {
                ErrorBar.Show("登录失败：" + ex.Message);
            }
            finally
            {
                LoginBusy.IsActive = false;
                LoginButton.IsEnabled = true;
            }
        }

        private async void OnAuthorize(object sender, RoutedEventArgs e)
        {
            try
            {
                _authorization = new DiscourseAuthorization(_session.Site.BaseUrl);
                Payload.Text = "";
                FinishButton.IsEnabled = await global::Windows.System.Launcher.LaunchUriAsync(_authorization.RequestUri);
                if (!FinishButton.IsEnabled) ErrorBar.Show(Strings.Get("BrowserUnavailable"));
            }
            catch (Exception ex) { ErrorBar.Show(ex.Message); }
        }

        private async void OnFinishAuthorization(object sender, RoutedEventArgs e)
        {
            if (_authorization == null || !FinishButton.IsEnabled) return;
            FinishButton.IsEnabled = false;
            try
            {
                var key = _authorization.ReadResponse(Payload.Text);
                _session.SetProfile(await ((DiscourseApi)_session.Api).LoginAsync(key));
                await SiteCache.ClearAsync(_session.Host);
                _authorization = null;
                Payload.Text = "";
                RefreshUi();
            }
            catch (Exception ex) { ErrorBar.Show(ex.Message); }
            finally { FinishButton.IsEnabled = _authorization != null; }
        }

        private async void OnLogout(object sender, RoutedEventArgs e)
        {
            try
            {
                await _session.Api.LogoutAsync();
            }
            catch
            {
            }
            _session.ClearProfile();
            await SiteCache.ClearAsync(_session.Host);
            await _session.LoadAsync(true);
            RefreshUi();
            ErrorBar.Show("已退出登录。");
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
