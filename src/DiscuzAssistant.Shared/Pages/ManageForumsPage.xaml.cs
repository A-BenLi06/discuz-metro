using System;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Services;
using DiscuzAssistant.ViewModels;
using Windows.UI.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace DiscuzAssistant.Pages
{
    /// <summary>
    /// 论坛管理：选中条目后由命令栏提供 重命名 / 上移 / 下移 / 删除 / 清缓存。
    /// </summary>
    public sealed partial class ManageForumsPage : Page
    {
        private ForumSession _renaming;

        public ManageForumsPage()
        {
            InitializeComponent();
            PageLayout.Initialize(this, HeaderGrid, ContentRoot);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            TheList.ItemsSource = AppState.Sessions;
            EmptyPanel.Visibility = AppState.Sessions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RefreshList()
        {
            TheList.ItemsSource = null;
            TheList.ItemsSource = AppState.Sessions;
            EmptyPanel.Visibility = AppState.Sessions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateCommands();
            AppState.SectionsDirty = true;
        }

        private ForumSession Selected
        {
            get { return TheList.SelectedItem as ForumSession; }
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateCommands();
        }

        private void UpdateCommands()
        {
            var has = Selected != null;
            RenameButton.IsEnabled = has;
            RemoveButton.IsEnabled = has;
            var idx = has ? AppState.Sessions.IndexOf(Selected) : -1;
            MoveUpButton.IsEnabled = has && idx > 0;
            MoveDownButton.IsEnabled = has && idx >= 0 && idx < AppState.Sessions.Count - 1;
        }

        private async void OnRename(object sender, RoutedEventArgs e)
        {
            var session = Selected;
            if (session == null)
            {
                return;
            }
            _renaming = session;
            RenameBox.Text = session.Site.Name;
            RenameLayer.Visibility = Visibility.Visible;
            var ignored = RenameBox.Focus(FocusState.Programmatic);
            await Task.FromResult(0);
        }

        private async void OnRenameSave(object sender, RoutedEventArgs e)
        {
            RenameLayer.Visibility = Visibility.Collapsed;
            if (_renaming != null && !string.IsNullOrWhiteSpace(RenameBox.Text))
            {
                await ApplyChangeAsync(AppState.RenameAsync(_renaming.Host, RenameBox.Text));
            }
            _renaming = null;
        }

        private void OnRenameCancel(object sender, RoutedEventArgs e)
        {
            RenameLayer.Visibility = Visibility.Collapsed;
            _renaming = null;
        }

        private async void OnMoveUp(object sender, RoutedEventArgs e)
        {
            var session = Selected;
            if (session != null)
            {
                await ApplyChangeAsync(AppState.MoveAsync(session.Host, -1));
            }
        }

        private async void OnMoveDown(object sender, RoutedEventArgs e)
        {
            var session = Selected;
            if (session != null)
            {
                await ApplyChangeAsync(AppState.MoveAsync(session.Host, 1));
            }
        }

        private async void OnRemove(object sender, RoutedEventArgs e)
        {
            var session = Selected;
            if (session == null)
            {
                return;
            }
            var dialog = new MessageDialog(
                string.Format("确定删除「{0}」吗？该论坛的登录状态与缓存也会一并清除。", session.Site.Name),
                "删除论坛");
            dialog.Commands.Add(new UICommand("删除"));
            dialog.Commands.Add(new UICommand("取消"));
            dialog.DefaultCommandIndex = 0;
            dialog.CancelCommandIndex = 1;
            var choice = await dialog.ShowAsync();
            if (choice.Label == "删除")
            {
                if (await ApplyChangeAsync(AppState.RemoveSiteAsync(session.Host))) ErrorBar.Show("已删除。");
            }
        }

        private async Task<bool> ApplyChangeAsync(Task change)
        {
            try { await change; RefreshList(); return true; }
            catch (Exception ex) { ErrorBar.Show(ex.Message); return false; }
        }

        private async void OnClearCache(object sender, RoutedEventArgs e)
        {
            foreach (var s in AppState.Sessions)
            {
                await SiteCache.ClearAsync(s.Host);
            }
            ErrorBar.Show("缓存已清空，返回首页会重新从网络加载。");
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }
    }
}
