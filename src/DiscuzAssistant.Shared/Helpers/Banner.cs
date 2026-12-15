using System;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace DiscuzAssistant.Helpers
{
    public enum BannerKind
    {
        Info,
        Success,
        Error
    }

    /// <summary>
    /// 页内消息条：支持 Info / Success / Error 语义色、状态徽标、手势关闭与跨页暂存。
    /// </summary>
    public sealed class Banner : Grid
    {
        private static readonly SolidColorBrush InfoBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0x00, 0x72, 0xC6));
        private static readonly SolidColorBrush SuccessBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0x1E, 0x71, 0x45));
        private static readonly SolidColorBrush ErrorBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0xB9, 0x1D, 0x47));
        private static readonly SolidColorBrush GlyphBandBrush = new SolidColorBrush(Color.FromArgb(0x26, 0x00, 0x00, 0x00));
        private static readonly SolidColorBrush BottomEdgeBrush = new SolidColorBrush(Color.FromArgb(0x33, 0x00, 0x00, 0x00));

        private static string _pendingMessage;
        private static BannerKind _pendingKind;

        private readonly TextBlock _glyph;
        private readonly TextBlock _text;
        private readonly DispatcherTimer _timer;

        public Banner()
        {
            Visibility = Visibility.Collapsed;
            Background = ErrorBrush;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Top;

            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _glyph = new TextBlock
            {
                Text = "!",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var glyphBox = new Border
            {
                Background = GlyphBandBrush,
                Child = _glyph
            };
            Children.Add(glyphBox);

            _text = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontSize = 14,
                Foreground = new SolidColorBrush(Colors.White),
                Margin = new Thickness(14, 10, 8, 10),
                VerticalAlignment = VerticalAlignment.Center
            };
            SetColumn(_text, 1);
            Children.Add(_text);

            var close = new Button
            {
                Content = "✕",
                FontSize = 13,
                Foreground = new SolidColorBrush(Colors.White),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(12, 8, 14, 8),
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 0,
                MinHeight = 0
            };
            close.Click += OnCloseClick;
            SetColumn(close, 2);
            Children.Add(close);

            var edge = new Border
            {
                Height = 1,
                Background = BottomEdgeBrush,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false
            };
            SetColumnSpan(edge, 3);
            Children.Add(edge);

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.5) };
            _timer.Tick += OnTick;
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Hide();
        }

        private void OnTick(object sender, object e)
        {
            Hide();
        }

        public void Hide()
        {
            _timer.Stop();
            Visibility = Visibility.Collapsed;
        }

        public void Show(string message, BannerKind kind = BannerKind.Error)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }
            Background = kind == BannerKind.Success ? SuccessBrush : kind == BannerKind.Info ? InfoBrush : ErrorBrush;
            _glyph.Text = kind == BannerKind.Success ? "✓" : kind == BannerKind.Info ? "i" : "!";
            _text.Text = message;
            Visibility = Visibility.Visible;
            _timer.Stop();
            _timer.Start();
        }

        public void ShowSuccess(string message) { Show(message, BannerKind.Success); }
        public void ShowInfo(string message) { Show(message, BannerKind.Info); }
        public void ShowError(string message) { Show(message, BannerKind.Error); }

        public static void Queue(string message, BannerKind kind = BannerKind.Info)
        {
            _pendingMessage = message;
            _pendingKind = kind;
        }

        public void FlushPending()
        {
            if (!string.IsNullOrEmpty(_pendingMessage))
            {
                var msg = _pendingMessage;
                var kind = _pendingKind;
                _pendingMessage = null;
                Show(msg, kind);
            }
        }
    }
}
