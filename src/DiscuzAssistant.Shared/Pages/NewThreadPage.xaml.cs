using System;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 发表新主题。
    /// </summary>
    public sealed partial class NewThreadPage : Page
    {
        private ForumSession _session;
        private NewThreadNavArgs _args;

        public NewThreadPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this, HeaderGrid, ContentScroll);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _args = e.Parameter as NewThreadNavArgs;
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
            SubText.Text = _args.ForumName + " · " + _session.Site.Name;
        }

        private async void OnPost(object sender, RoutedEventArgs e)
        {
            if (SendBusy.IsActive)
            {
                return;
            }
            var subject = SubjectBox.Text;
            var message = MessageBox2.Text;
            if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(message))
            {
                ErrorBar.Show("标题和正文都不能为空。");
                return;
            }

            SendBusy.IsActive = true;
            PostButton.IsEnabled = false;
            try
            {
                var error = await _session.Api.SendThreadAsync(_args.Fid, subject.Trim(), message);
                if (error == null)
                {
                    ErrorBar.Show("发表成功。");
                    Nav.Back();
                }
                else
                {
                    ErrorBar.Show(error);
                }
            }
            catch (Exception ex)
            {
                ErrorBar.Show("发表失败：" + ex.Message);
            }
            finally
            {
                SendBusy.IsActive = false;
                PostButton.IsEnabled = true;
            }
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }
    }
}
