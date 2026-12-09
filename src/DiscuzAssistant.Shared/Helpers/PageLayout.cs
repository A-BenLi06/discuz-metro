using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DiscuzAssistant.Helpers
{
    public static class PageLayout
    {
        public static void Initialize(Page page, FrameworkElement header, FrameworkElement body)
        {
            page.SizeChanged += (sender, args) => Apply(args.NewSize.Width, header, body);
            Apply(Window.Current.Bounds.Width, header, body);
        }

        private static void Apply(double width, FrameworkElement header, FrameworkElement body)
        {
            var resources = Application.Current.Resources;
            var size = width < 680 ? "Compact" : width < 1024 ? "Medium" : "Wide";
            header.Margin = (Thickness)resources[size + "HeaderInset"];
            body.Margin = (Thickness)resources[size + "BodyInset"];
        }
    }
}
