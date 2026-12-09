using System;
using DiscuzAssistant.Models;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DiscuzAssistant.Helpers
{
    /// <summary>页面导航助手。</summary>
    public static class Nav
    {
        private static Frame Frame
        {
            get { return (Frame)Window.Current.Content; }
        }

        public static void Go(Type page, object parameter = null)
        {
            var f = Frame;
            if (f != null)
            {
                f.Navigate(page, parameter);
            }
        }

        public static void Back()
        {
            var f = Frame;
            if (f != null && f.CanGoBack)
            {
                f.GoBack();
            }
        }
    }
}
