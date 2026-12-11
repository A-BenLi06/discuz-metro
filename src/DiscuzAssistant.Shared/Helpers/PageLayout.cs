using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DiscuzAssistant.Helpers
{
    public static class PageLayout
    {
        public static void Initialize(Page page, FrameworkElement header, FrameworkElement body)
        {
            Initialize(page, header, body, null);
        }

        public static void Initialize(Page page, FrameworkElement header, FrameworkElement topOrBody, Control scrollBody)
        {
            page.SizeChanged += (sender, args) => Apply(args.NewSize.Width, header, topOrBody, scrollBody);
            Apply(Window.Current.Bounds.Width, header, topOrBody, scrollBody);
        }

        private static void Apply(double width, FrameworkElement header, FrameworkElement topOrBody, Control scrollBody)
        {
            if (width <= 0) return;
            var resources = Application.Current.Resources;
            var size = width < 680 ? "Compact" : width < 1024 ? "Medium" : "Wide";
            header.Margin = (Thickness)resources[size + "HeaderInset"];
            var bodyInset = (Thickness)resources[size + "BodyInset"];

            if (scrollBody != null)
            {
                if (topOrBody != null)
                {
                    topOrBody.Margin = new Thickness(bodyInset.Left, 10, bodyInset.Right, 0);
                }
                scrollBody.Margin = new Thickness(0);
                scrollBody.Padding = new Thickness(bodyInset.Left, 0, bodyInset.Right, bodyInset.Bottom);
            }
            else if (topOrBody is Control)
            {
                topOrBody.Margin = new Thickness(0);
                ((Control)topOrBody).Padding = bodyInset;
            }
            else if (topOrBody != null)
            {
                topOrBody.Margin = bodyInset;
            }
        }
    }
}
