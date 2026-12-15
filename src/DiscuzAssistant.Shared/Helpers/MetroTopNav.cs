using System;
using DiscuzAssistant.Pages;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// Windows 8.1 顶部全局导航 AppBar（右键或顶部边缘滑出，与底部情境命令栏配合）。
    /// </summary>
    internal static class MetroTopNav
    {
        public static Action OpenSettingsFlyout { get; set; }

        public static void Attach(Page page, string currentKey)
        {
#if WINDOWS_APP
            if (page == null) return;

            var bar = new AppBar
            {
                Background = MetroColors.ChromeSurface,
                BorderBrush = MetroColors.Accent,
                BorderThickness = new Thickness(0, 0, 0, 2)
            };

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(48, 12, 38, 12)
            };

            row.Children.Add(CreateTile(page, currentKey, "home", "首页", Symbol.Home, Nav.GoHome));
            row.Children.Add(CreateTile(page, currentKey, "latest", "最新主题", Symbol.List, () => Nav.Go(typeof(LibraryPage))));
            row.Children.Add(CreateTile(page, currentKey, "saved", "我的收藏", Symbol.Favorite, () => Nav.Go(typeof(LibraryPage), LibraryPage.BookmarksView)));
            row.Children.Add(CreateTile(page, currentKey, "manage", "管理论坛", Symbol.Setting, () => Nav.Go(typeof(ManageForumsPage))));
            row.Children.Add(CreateTile(page, currentKey, "prefs", "阅读设置", Symbol.FontSize, () =>
            {
                if (OpenSettingsFlyout != null) OpenSettingsFlyout();
                else Nav.Go(typeof(AboutPage));
            }));
            row.Children.Add(CreateTile(page, currentKey, "about", "关于", Symbol.Message, () => Nav.Go(typeof(AboutPage))));

            bar.Content = new ScrollViewer
            {
                HorizontalScrollMode = ScrollMode.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = row
            };
            page.TopAppBar = bar;
#endif
        }

#if WINDOWS_APP
        private static Button CreateTile(Page page, string currentKey, string key, string label, Symbol symbol, Action action)
        {
            bool active = currentKey == key;
            var grid = new Grid();
            var contentGrid = new Grid { Margin = new Thickness(12, 10, 12, 10) };
            contentGrid.Children.Add(new SymbolIcon(symbol)
            {
                Foreground = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            });
            contentGrid.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 14,
                FontWeight = FontWeights.SemiLight,
                Foreground = new SolidColorBrush(Colors.White),
                VerticalAlignment = VerticalAlignment.Bottom
            });
            grid.Children.Add(contentGrid);
            if (active)
            {
                grid.Children.Add(new Border
                {
                    Height = 3,
                    Background = new SolidColorBrush(Colors.White),
                    VerticalAlignment = VerticalAlignment.Bottom
                });
            }

            var btn = new Button
            {
                Width = 124,
                Height = 68,
                Margin = new Thickness(0, 0, 10, 0),
                Background = active ? MetroColors.Accent : MetroColors.NeutralTile,
                Content = grid
            };
            object tileStyle;
            if (Application.Current != null && Application.Current.Resources != null &&
                Application.Current.Resources.TryGetValue("MetroTileButtonStyle", out tileStyle) &&
                tileStyle is Style)
            {
                btn.Style = (Style)tileStyle;
            }
            btn.Click += (s, e) =>
            {
                if (page.TopAppBar != null) page.TopAppBar.IsOpen = false;
                if (active) return;
                action();
            };
            return btn;
        }
#endif
    }
}
