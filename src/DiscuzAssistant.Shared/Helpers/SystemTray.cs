namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// Windows Phone 8.1 顶部系统状态栏进度提示（Desktop 为空实现）。
    /// </summary>
    internal static class SystemTray
    {
        public static void SetProgress(bool busy, string text = null)
        {
#if WINDOWS_PHONE_APP
            try
            {
                var bar = Windows.UI.ViewManagement.StatusBar.GetForCurrentView();
                if (bar == null || bar.ProgressIndicator == null) return;
                bar.ProgressIndicator.Text = text ?? "";
                if (busy)
                {
                    var ignored = bar.ProgressIndicator.ShowAsync();
                }
                else
                {
                    var ignored = bar.ProgressIndicator.HideAsync();
                }
            }
            catch
            {
            }
#endif
        }
    }
}
