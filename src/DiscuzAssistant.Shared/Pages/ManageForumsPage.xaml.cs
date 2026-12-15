using System;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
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
    /// 论坛管理：支持行内按钮与命令栏重命名 / 上移 / 下移 / 删除 / 清缓存。
    /// </summary>
    public sealed partial class ManageForumsPage : Page
    {
        private ForumSession _renaming;
        private readonly Func<bool> _dismissOverlayHandler;

        public ManageForumsPage()
        {
            InitializeComponent();
            MetroTopNav.Attach(this, "manage");
            PageLayout.Initialize(this, HeaderGrid, TheList);
            _dismissOverlayHandler = DismissRenameOverlay;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            AppShortcuts.PushOverlay(_dismissOverlayHandler);
            ErrorBar.FlushPending();
            if (TheList.ItemsSource != AppState.Sessions)
            {
                TheList.ItemsSource = AppState.Sessions;
            }
            UpdateEmptyAndCommands();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            AppShortcuts.PopOverlay(_dismissOverlayHandler);
            base.OnNavigatedFrom(e);
        }

        private void OnPageSizeChanged(object sender, SizeChangedEventArgs e)
        {
            bool compact = e.NewSize.Width < 600;
            if (compact)
            {
                Grid.SetRow(HeaderActions, 1);
                Grid.SetColumn(HeaderActions, 1);
                Grid.SetColumnSpan(HeaderActions, 2);
                HeaderActions.Margin = new Thickness(0, 8, 0, 0);
            }
            else
            {
                Grid.SetRow(HeaderActions, 0);
                Grid.SetColumn(HeaderActions, 2);
                Grid.SetColumnSpan(HeaderActions, 1);
                HeaderActions.Margin = new Thickness(12, 0, 0, 0);
            }
        }

        private void UpdateEmptyAndCommands()
        {
            EmptyPanel.Visibility = AppState.Sessions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateCommands();
        }

        private ForumSession Selected
        {
            get { return TheList.SelectedItem as ForumSession; }
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateCommands();
            if (Selected != null)
            {
                BottomBar.IsOpen = true;
            }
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

        private void StartRename(ForumSession session)
        {
            if (session == null) return;
            _renaming = session;
            RenameBox.Text = session.Site.Name;
            RenameBox.SelectionStart = RenameBox.Text.Length;
            RenameLayer.Visibility = Visibility.Visible;
            var ignored = RenameBox.Focus(FocusState.Programmatic);
        }

        private void OnRename(object sender, RoutedEventArgs e)
        {
            StartRename(Selected);
        }

        private void OnRowRename(object sender, RoutedEventArgs e)
        {
            StartRename(((FrameworkElement)sender).Tag as ForumSession);
        }

        private async void OnRenameSave(object sender, RoutedEventArgs e)
        {
            var target = _renaming;
            RenameLayer.Visibility = Visibility.Collapsed;
            _renaming = null;
            if (target != null && !string.IsNullOrWhiteSpace(RenameBox.Text))
            {
                if (await ApplyChangeAsync(AppState.RenameAsync(target.Host, RenameBox.Text), target))
                {
                    ErrorBar.ShowSuccess("已保存论坛名称。");
                }
            }
        }

        private void OnRenameCancel(object sender, RoutedEventArgs e)
        {
            RenameLayer.Visibility = Visibility.Collapsed;
            _renaming = null;
        }

        private bool DismissRenameOverlay()
        {
            if (RenameLayer.Visibility == Visibility.Visible)
            {
                OnRenameCancel(this, null);
                return true;
            }
            return false;
        }

        private void OnRenameKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                OnRenameSave(sender, e);
            }
        }

        private async void OnMoveUp(object sender, RoutedEventArgs e)
        {
            await MoveSessionAsync(Selected, -1);
        }

        private async void OnRowMoveUp(object sender, RoutedEventArgs e)
        {
            await MoveSessionAsync(((FrameworkElement)sender).Tag as ForumSession, -1);
        }

        private async void OnMoveDown(object sender, RoutedEventArgs e)
        {
            await MoveSessionAsync(Selected, 1);
        }

        private async void OnRowMoveDown(object sender, RoutedEventArgs e)
        {
            await MoveSessionAsync(((FrameworkElement)sender).Tag as ForumSession, 1);
        }

        private async Task MoveSessionAsync(ForumSession session, int delta)
        {
            if (session == null) return;
            await ApplyChangeAsync(AppState.MoveAsync(session.Host, delta), session);
        }

        private void OnRemove(object sender, RoutedEventArgs e)
        {
            var ignored = RemoveSessionAsync(Selected);
        }

        private void OnRowRemove(object sender, RoutedEventArgs e)
        {
            var ignored = RemoveSessionAsync(((FrameworkElement)sender).Tag as ForumSession);
        }

        private async Task RemoveSessionAsync(ForumSession session)
        {
            if (session == null) return;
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
                if (await ApplyChangeAsync(AppState.RemoveSiteAsync(session.Host), null))
                {
                    ErrorBar.ShowInfo("已删除。");
                }
            }
        }

        private async Task<bool> ApplyChangeAsync(Task change, ForumSession keepSelected)
        {
            try
            {
                await change;
                if (keepSelected != null && AppState.Sessions.Contains(keepSelected))
                {
                    TheList.SelectedItem = keepSelected;
                }
                UpdateEmptyAndCommands();
                return true;
            }
            catch (Exception ex)
            {
                ErrorBar.ShowError(ex.Message);
                return false;
            }
        }

        private void OnAddForum(object sender, RoutedEventArgs e)
        {
            Nav.Go(typeof(AddForumPage));
        }

        private async void OnClearCache(object sender, RoutedEventArgs e)
        {
            foreach (var s in AppState.Sessions)
            {
                await SiteCache.ClearAsync(s.Host);
                s.BoardsDirty = true;
            }
            await IconCache.ClearAsync();
            await AppState.ClearSiteIconsAsync();
            ErrorBar.ShowSuccess("缓存与图标已清空，返回首页会重新从网络加载。");
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            Nav.Back();
        }
    }
}
