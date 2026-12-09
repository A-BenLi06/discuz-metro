using System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 页内消息条（用于展示错误/提示，避免频繁弹窗）。
    /// </summary>
    public sealed class Banner : Grid
    {
        private readonly TextBlock _text;
        private readonly DispatcherTimer _timer;

        public Banner()
        {
            Visibility = Visibility.Collapsed;
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x8A, 0x1F, 0x1F));
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Top;

            _text = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13.5,
                Margin = new Thickness(14, 9, 14, 9)
            };
            Children.Add(_text);

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _timer.Tick += OnTick;
        }

        private void OnTick(object sender, object e)
        {
            _timer.Stop();
            Visibility = Visibility.Collapsed;
        }

        public void Show(string message)
        {
            _text.Text = message;
            Visibility = Visibility.Visible;
            _timer.Stop();
            _timer.Start();
        }
    }
}
