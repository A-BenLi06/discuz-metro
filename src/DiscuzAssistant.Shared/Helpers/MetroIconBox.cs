using System;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 锐利直角 Metro 图标块：图片仅在解码成功后显示并自动附带暗/浅对比底托，加载中或失败时无缝显示首字彩块。
    /// </summary>
    public sealed class MetroIconBox : Grid
    {
        private static readonly SolidColorBrush LightBackingBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0xF0, 0xF0, 0xF0));
        private static readonly SolidColorBrush LightBorderBrush = new SolidColorBrush(Color.FromArgb(0x24, 0x00, 0x00, 0x00));
        private static readonly SolidColorBrush DarkBackingBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0x24, 0x24, 0x24));
        private static readonly SolidColorBrush DarkBorderBrush = new SolidColorBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush FallbackStrokeBrush = new SolidColorBrush(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush WhiteBrush = new SolidColorBrush(Colors.White);

        public static readonly DependencyProperty IconUrlProperty = DependencyProperty.Register(
            "IconUrl", typeof(string), typeof(MetroIconBox), new PropertyMetadata(null, OnIconPropertyChanged));

        public static readonly DependencyProperty FallbackTextProperty = DependencyProperty.Register(
            "FallbackText", typeof(string), typeof(MetroIconBox), new PropertyMetadata("", OnAppearanceChanged));

        public static readonly DependencyProperty FallbackBrushProperty = DependencyProperty.Register(
            "FallbackBrush", typeof(Brush), typeof(MetroIconBox), new PropertyMetadata(null, OnAppearanceChanged));

        public static readonly DependencyProperty LightBackingProperty = DependencyProperty.Register(
            "LightBacking", typeof(bool), typeof(MetroIconBox), new PropertyMetadata(true, OnAppearanceChanged));

        public static readonly DependencyProperty IconPaddingProperty = DependencyProperty.Register(
            "IconPadding", typeof(Thickness), typeof(MetroIconBox), new PropertyMetadata(new Thickness(3), OnAppearanceChanged));

        public static readonly DependencyProperty FallbackFontSizeProperty = DependencyProperty.Register(
            "FallbackFontSize", typeof(double), typeof(MetroIconBox), new PropertyMetadata(18.0, OnAppearanceChanged));

        private readonly Border _fallbackHost;
        private readonly TextBlock _fallbackText;
        private readonly Border _imageHost;
        private readonly Image _image;
        private int _requestId;
        private string _activeUrl;

        public string IconUrl
        {
            get { return (string)GetValue(IconUrlProperty); }
            set { SetValue(IconUrlProperty, value); }
        }

        public string FallbackText
        {
            get { return (string)GetValue(FallbackTextProperty); }
            set { SetValue(FallbackTextProperty, value); }
        }

        public Brush FallbackBrush
        {
            get { return (Brush)GetValue(FallbackBrushProperty); }
            set { SetValue(FallbackBrushProperty, value); }
        }

        public bool LightBacking
        {
            get { return (bool)GetValue(LightBackingProperty); }
            set { SetValue(LightBackingProperty, value); }
        }

        public Thickness IconPadding
        {
            get { return (Thickness)GetValue(IconPaddingProperty); }
            set { SetValue(IconPaddingProperty, value); }
        }

        public double FallbackFontSize
        {
            get { return (double)GetValue(FallbackFontSizeProperty); }
            set { SetValue(FallbackFontSizeProperty, value); }
        }

        public MetroIconBox()
        {
            _fallbackText = new TextBlock
            {
                Text = "",
                FontSize = 18.0,
                FontWeight = FontWeights.Light,
                Foreground = WhiteBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _fallbackHost = new Border
            {
                Background = MetroColors.NeutralTile,
                BorderBrush = FallbackStrokeBrush,
                BorderThickness = new Thickness(1),
                Child = _fallbackText
            };

            _image = new Image
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _image.ImageOpened += OnImageOpened;
            _image.ImageFailed += OnImageFailed;

            _imageHost = new Border
            {
                Visibility = Visibility.Collapsed,
                Background = LightBackingBrush,
                BorderBrush = LightBorderBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3),
                Child = _image
            };

            Children.Add(_fallbackHost);
            Children.Add(_imageHost);
            UpdateAppearance();
        }

        private static void OnIconPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((MetroIconBox)d).ReloadIcon();
        }

        private static void OnAppearanceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((MetroIconBox)d).UpdateAppearance();
        }

        private void UpdateAppearance()
        {
            _fallbackText.Text = FallbackText ?? "";
            _fallbackText.FontSize = FallbackFontSize;
            _fallbackHost.Background = FallbackBrush ?? MetroColors.NeutralTile;

            bool light = LightBacking;
            _imageHost.Background = light ? LightBackingBrush : DarkBackingBrush;
            _imageHost.BorderBrush = light ? LightBorderBrush : DarkBorderBrush;
            _imageHost.Padding = IconPadding;
        }

        private async void ReloadIcon()
        {
            var url = IconUrl;
            Uri quickMem;
            if (!string.IsNullOrWhiteSpace(url) &&
                string.Equals(_activeUrl, url, StringComparison.Ordinal) &&
                _imageHost.Visibility == Visibility.Visible &&
                IconCache.TryGetMemoryCached(url, out quickMem))
            {
                return;
            }

            int req = ++_requestId;
            _activeUrl = url;
            _imageHost.Visibility = Visibility.Collapsed;
            _fallbackHost.Visibility = Visibility.Visible;
            _image.Source = null;

            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            Uri localUri;
            if (!IconCache.TryGetMemoryCached(url, out localUri))
            {
                localUri = await IconCache.ResolveAsync(url);
                if (req != _requestId || localUri == null)
                {
                    return;
                }
            }

            try
            {
                var bmp = new BitmapImage
                {
                    DecodePixelHeight = 72,
                    UriSource = localUri
                };
                _image.Tag = req;
                _image.Source = bmp;
            }
            catch
            {
                if (req == _requestId)
                {
                    _imageHost.Visibility = Visibility.Collapsed;
                    _fallbackHost.Visibility = Visibility.Visible;
                }
            }
        }

        private void OnImageOpened(object sender, RoutedEventArgs e)
        {
            if (Equals(_image.Tag, _requestId))
            {
                _imageHost.Visibility = Visibility.Visible;
                _fallbackHost.Visibility = Visibility.Collapsed;
            }
        }

        private void OnImageFailed(object sender, ExceptionRoutedEventArgs e)
        {
            if (Equals(_image.Tag, _requestId))
            {
                _imageHost.Visibility = Visibility.Collapsed;
                _fallbackHost.Visibility = Visibility.Visible;
                _image.Source = null;
            }
        }
    }
}
