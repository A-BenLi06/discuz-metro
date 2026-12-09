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
    /// 登录成功后 Cookie 由 CookieVault 持久化，重启后仍保持登录。
    /// </summary>
    public sealed partial class LoginPage : Page
    {
        private ForumSession _session;

        public LoginPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this);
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
            LoginForm.Visibility = loggedIn ? Visibility.Collapsed : Visibility.Visible;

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
                var result = await _session.Api.LoginAsync(user.Trim(), pass, questionId, answer);

                if (result.Succeed)
                {
                    _session.SetProfile(result.Profile);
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
