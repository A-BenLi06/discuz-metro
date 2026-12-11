using System;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.ViewModels;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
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

        private void OnSubjectChanged(object sender, TextChangedEventArgs e)
        {
            SubjectCountText.Text = string.Format("{0} / 80", SubjectBox.Text.Length);
        }

        private void OnMessageKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                var ctrl = (Window.Current.CoreWindow.GetKeyState(VirtualKey.Control) & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;
                if (ctrl)
                {
                    e.Handled = true;
                    OnPost(sender, e);
                }
            }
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
                ErrorBar.ShowError("标题和正文都不能为空。");
                return;
            }

            SendBusy.IsActive = true;
            PostButton.IsEnabled = false;
            try
            {
                var error = await _session.Api.SendThreadAsync(_args.Fid, subject.Trim(), message);
                if (error == null)
                {
                    AppState.ThreadsDirtyKey = _args.Host + "|" + _args.Fid;
                    Banner.Queue("主题已发表。", BannerKind.Success);
                    Nav.Back();
                }
                else
                {
                    ErrorBar.ShowError(error);
                }
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError("发表失败：" + ex.Message);
            }
            finally
            {
                SendBusy.IsActive = false;
                PostButton.IsEnabled = true;
            }
        }

        private async void OnBack(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(SubjectBox.Text) || !string.IsNullOrWhiteSpace(MessageBox2.Text))
            {
                var dialog = new MessageDialog("当前草稿尚未发表，确定放弃并返回吗？", "放弃草稿");
                dialog.Commands.Add(new UICommand("放弃"));
                dialog.Commands.Add(new UICommand("继续编辑"));
                dialog.DefaultCommandIndex = 1;
                dialog.CancelCommandIndex = 1;
                var choice = await dialog.ShowAsync();
                if (choice.Label != "放弃") return;
            }
            Nav.Back();
        }
    }
}
