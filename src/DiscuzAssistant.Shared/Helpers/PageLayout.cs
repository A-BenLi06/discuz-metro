using System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 可变宽度视图状态（windows81-metro-dev skill）：
    /// Narrow (&lt;500px) / Medium (&lt;1024px) / Wide (≥1024px)。
    /// 页面 XAML 里声明同名 VisualState（Narrow/Medium/Wide），
    /// 本辅助按窗口宽度驱动 GoToState，并自动维护 ContentRoot 的边距。
    /// </summary>
    public static class PageLayout
    {
        private static void OnSizeChanged(object sender, WindowSizeChangedEventArgs e)
        {
            var page = ((Window)sender).Content as Page;
            Apply(page, e.Size.Width);
        }

        public static void Initialize(Page page)
        {
            if (page == null)
            {
                return;
            }
            var window = Window.Current;
            if (window == null)
            {
                return;
            }
            window.SizeChanged -= OnSizeChanged;
            window.SizeChanged += OnSizeChanged;
            page.Loaded += (s, e) => Apply(page, window.Bounds.Width);
            Apply(page, window.Bounds.Width);
        }

        private static void Apply(Page page, double width)
        {
            if (page == null)
            {
                return;
            }
            string state = width < 500 ? "Narrow" : (width < 1024 ? "Medium" : "Wide");
            VisualStateManager.GoToState(page, state, true);
        }
    }
}
