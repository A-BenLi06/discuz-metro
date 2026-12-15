using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Shapes;

namespace DiscuzAssistant.Helpers
{
    internal sealed class PostImageInfo
    {
        public Uri DisplayUri { get; set; }
        public Uri FullUri { get; set; }
        public Uri FallbackLink { get; set; }
        public string Caption { get; set; }
    }

    /// <summary>
    /// 多块级原生富文本渲染器：支持嵌套引用、代码块、表格、行内表情、无图省流与大图点击看图。
    /// </summary>
    internal static class PostBody
    {
        private static readonly SolidColorBrush TextBrush = new SolidColorBrush(Color.FromArgb(0xDE, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush MutedBrush = new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush CodeBorderBrush = new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush CodeTextBrush = new SolidColorBrush(Color.FromArgb(0xDE, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush TableAltBrush = new SolidColorBrush(Color.FromArgb(255, 34, 34, 34));
        private static readonly SolidColorBrush TableHeaderBrush = new SolidColorBrush(Color.FromArgb(255, 48, 48, 48));

        public static void Render(Panel host, string html, Uri root, Action<Uri> openLink, Action<Uri, Uri> openImage)
        {
            host.Children.Clear();
            var document = new HtmlDocument();
            document.LoadHtml(html ?? "");

            double bodySize = ReadingPrefs.BodyFontSize;
            var ctx = new RenderContext
            {
                Host = host,
                Root = root,
                OpenLink = openLink,
                OpenImage = openImage,
                BaseFontSize = bodySize,
                BaseLineHeight = ReadingPrefs.BodyLineHeight,
                NoImageMode = ReadingPrefs.NoImageMode
            };

            RenderNodes(ctx, document.DocumentNode.ChildNodes, 0, null, false, bodySize, FontWeights.Normal);
            ctx.FlushRichText();

            if (host.Children.Count == 0)
            {
                host.Children.Add(new TextBlock
                {
                    Text = "（无正文内容）",
                    FontSize = 14,
                    Foreground = MutedBrush,
                    Margin = new Thickness(0, 2, 0, 2)
                });
            }
        }

        public static List<PostImageInfo> ExtractImages(string html, Uri root, string caption)
        {
            var result = new List<PostImageInfo>();
            if (string.IsNullOrEmpty(html)) return result;
            var document = new HtmlDocument();
            document.LoadHtml(html);
            CollectImages(document.DocumentNode.ChildNodes, root, null, caption, result, 0);
            return result;
        }

        private static void CollectImages(HtmlNodeCollection nodes, Uri root, Uri linkHref, string caption, List<PostImageInfo> result, int depth)
        {
            if (depth > 64 || nodes == null) return;
            foreach (var node in nodes)
            {
                if (node.NodeType != HtmlNodeType.Element) continue;
                if (node.Name == "script" || node.Name == "style" || node.Name == "iframe" || node.Name == "object" || node.Name == "head") continue;

                if (node.Name == "img")
                {
                    Uri displaySrc;
                    Uri fullSrc;
                    if (ResolveImageUris(node, root, out displaySrc, out fullSrc) && !IsSmallEmoji(node, displaySrc))
                    {
                        result.Add(new PostImageInfo
                        {
                            DisplayUri = displaySrc,
                            FullUri = fullSrc,
                            FallbackLink = linkHref ?? fullSrc,
                            Caption = caption
                        });
                    }
                    continue;
                }

                var nextLink = node.Name == "a" ? (WebAddress(root, node.GetAttributeValue("href", "")) ?? linkHref) : linkHref;
                CollectImages(node.ChildNodes, root, nextLink, caption, result, depth + 1);
            }
        }

        public static string ExtractPlainText(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            var sb = new StringBuilder();
            CollectPlainText(doc.DocumentNode, sb);
            return Regex.Replace(sb.ToString(), @"\n{3,}", "\n\n").Trim();
        }

        private static void CollectPlainText(HtmlNode node, StringBuilder sb)
        {
            if (node.NodeType == HtmlNodeType.Comment) return;
            if (node.NodeType == HtmlNodeType.Text)
            {
                sb.Append(WebUtility.HtmlDecode(((HtmlTextNode)node).Text));
                return;
            }
            if (node.Name == "script" || node.Name == "style" || node.Name == "iframe" || node.Name == "object") return;
            if (node.Name == "br") { sb.Append('\n'); return; }
            bool isBlock = node.Name == "p" || node.Name == "div" || node.Name == "li" || node.Name == "blockquote" || node.Name == "pre" || node.Name == "tr";
            if (node.Name == "li") sb.Append("• ");
            foreach (var child in node.ChildNodes) CollectPlainText(child, sb);
            if (isBlock) sb.Append('\n');
        }

        private sealed class RenderContext
        {
            public Panel Host;
            public Uri Root;
            public Action<Uri> OpenLink;
            public Action<Uri, Uri> OpenImage;
            public double BaseFontSize = 16.0;
            public double BaseLineHeight = 26.0;
            public bool NoImageMode;
            public RichTextBlock CurrentRich;
            public Paragraph CurrentPara;
            public double CurrentBlockBottom = 10;
            public int PendingBreaks;

            public void ApplyPendingBreaks()
            {
                if (PendingBreaks <= 0) return;
                int count = PendingBreaks;
                PendingBreaks = 0;
                if (CurrentPara == null || CurrentPara.Inlines.Count == 0) return;
                if (count >= 2)
                {
                    FlushRichText();
                }
                else
                {
                    CurrentPara.Inlines.Add(new LineBreak());
                }
            }

            public InlineCollection EnsureInlines()
            {
                if (CurrentRich == null)
                {
                    CurrentRich = new RichTextBlock
                    {
                        FontSize = BaseFontSize,
                        LineHeight = BaseLineHeight,
                        Foreground = TextBrush,
                        IsTextSelectionEnabled = true,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 0, 0, CurrentBlockBottom)
                    };
                    CurrentPara = new Paragraph();
                    CurrentRich.Blocks.Add(CurrentPara);
                    Host.Children.Add(CurrentRich);
                }
                else if (CurrentPara == null)
                {
                    CurrentPara = new Paragraph();
                    CurrentRich.Blocks.Add(CurrentPara);
                }
                return CurrentPara.Inlines;
            }

            public void FlushRichText()
            {
                PendingBreaks = 0;
                if (CurrentRich != null)
                {
                    if (CurrentPara != null && CurrentPara.Inlines.Count == 0 && CurrentRich.Blocks.Count == 1)
                    {
                        Host.Children.Remove(CurrentRich);
                    }
                    CurrentRich = null;
                    CurrentPara = null;
                    CurrentBlockBottom = 10;
                }
            }
        }

        private static Uri WebAddress(Uri root, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var decoded = WebUtility.HtmlDecode(value).Trim();
            if (decoded.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)) return null;
            Uri uri;
            return Uri.TryCreate(root, decoded, out uri) && (uri.Scheme == "https" || uri.Scheme == "http") ? uri : null;
        }

        private static bool IsPlaceholderImage(Uri uri)
        {
            if (uri == null) return true;
            var p = uri.AbsolutePath.ToLowerInvariant();
            return p.EndsWith("/none.gif") || p.EndsWith("/spacer.gif") || p.EndsWith("/pixel.gif");
        }

        private static bool IsSmallEmoji(HtmlNode imgNode, Uri src)
        {
            var cls = imgNode.GetAttributeValue("class", "").ToLowerInvariant();
            if (cls.Contains("emoji") || cls.Contains("smilie") || cls.Contains("smiley")) return true;
            var path = src.AbsolutePath.ToLowerInvariant();
            if (path.Contains("/smiley/") || path.Contains("/smilies/") || path.Contains("/emoji/") ||
                path.Contains("twemoji") || path.Contains("emojione") || path.Contains("static/image/smiley"))
            {
                return true;
            }
            int w, h;
            bool hasW = int.TryParse(imgNode.GetAttributeValue("width", ""), out w) && w > 0;
            bool hasH = int.TryParse(imgNode.GetAttributeValue("height", ""), out h) && h > 0;
            if ((hasW && w <= 42) || (hasH && h <= 42)) return true;
            return false;
        }

        private static void RenderNodes(
            RenderContext ctx,
            HtmlNodeCollection nodes,
            int depth,
            Uri linkHref,
            bool preformatted,
            double fontSize,
            FontWeight weight,
            bool italic = false,
            bool strikethrough = false,
            bool monospace = false)
        {
            if (depth > 64 || nodes == null) return;

            foreach (var node in nodes)
            {
                if (node.NodeType == HtmlNodeType.Comment) continue;

                if (node.NodeType == HtmlNodeType.Text)
                {
                    var text = WebUtility.HtmlDecode(((HtmlTextNode)node).Text);
                    if (!preformatted) text = Regex.Replace(text, @"[\t\n\r ]+", " ");
                    if (text.Length == 0) continue;
                    // 跳过块级节点或连续 <br> 间的纯空白缩进，避免破坏换行合并
                    if ((ctx.CurrentPara == null || ctx.PendingBreaks > 0) && string.IsNullOrWhiteSpace(text)) continue;

                    ctx.ApplyPendingBreaks();
                    var run = CreateStyledRun(text, fontSize, weight, italic, strikethrough, monospace);
                    AddInline(ctx, run, linkHref);
                    continue;
                }

                switch (node.Name)
                {
                    case "script":
                    case "style":
                    case "iframe":
                    case "object":
                    case "head":
                        continue;

                    case "br":
                        if (ctx.CurrentPara != null && ctx.CurrentPara.Inlines.Count > 0)
                        {
                            ctx.PendingBreaks++;
                        }
                        continue;

                    case "hr":
                        ctx.FlushRichText();
                        ctx.Host.Children.Add(new Rectangle
                        {
                            Height = 1,
                            Fill = MetroColors.Divider,
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                            Margin = new Thickness(0, 10, 0, 12)
                        });
                        continue;

                    case "blockquote":
                        ctx.FlushRichText();
                        RenderBlockquote(ctx, node, depth + 1, linkHref);
                        continue;

                    case "pre":
                        ctx.FlushRichText();
                        RenderCodeBlock(ctx, node);
                        continue;

                    case "table":
                        ctx.FlushRichText();
                        RenderTable(ctx, node, depth + 1, linkHref);
                        continue;

                    case "img":
                        RenderImage(ctx, node, linkHref);
                        continue;

                    case "p":
                    case "div":
                    case "ul":
                    case "ol":
                        ctx.FlushRichText();
                        RenderNodes(ctx, node.ChildNodes, depth + 1, linkHref, preformatted, fontSize, weight, italic, strikethrough, monospace);
                        ctx.FlushRichText();
                        continue;

                    case "li":
                        ctx.FlushRichText();
                        ctx.EnsureInlines().Add(CreateStyledRun("  •  ", fontSize, FontWeights.SemiBold, false, false, false));
                        RenderNodes(ctx, node.ChildNodes, depth + 1, linkHref, preformatted, fontSize, weight, italic, strikethrough, monospace);
                        ctx.FlushRichText();
                        continue;

                    case "h1":
                    case "h2":
                    case "h3":
                        ctx.FlushRichText();
                        ctx.CurrentBlockBottom = 10;
                        double hSize = node.Name == "h1" ? ctx.BaseFontSize + 6.0 : node.Name == "h2" ? ctx.BaseFontSize + 3.0 : ctx.BaseFontSize + 1.5;
                        RenderNodes(ctx, node.ChildNodes, depth + 1, linkHref, preformatted, hSize, FontWeights.SemiBold, italic, strikethrough, monospace);
                        ctx.FlushRichText();
                        continue;

                    case "b":
                    case "strong":
                        RenderNodes(ctx, node.ChildNodes, depth + 1, linkHref, preformatted, fontSize, FontWeights.SemiBold, italic, strikethrough, monospace);
                        continue;

                    case "i":
                    case "em":
                        RenderNodes(ctx, node.ChildNodes, depth + 1, linkHref, preformatted, fontSize, weight, true, strikethrough, monospace);
                        continue;

                    case "del":
                    case "s":
                    case "strike":
                        RenderNodes(ctx, node.ChildNodes, depth + 1, linkHref, preformatted, fontSize, weight, italic, true, monospace);
                        continue;

                    case "code":
                        RenderNodes(ctx, node.ChildNodes, depth + 1, linkHref, true, Math.Max(12.5, ctx.BaseFontSize - 1.5), weight, italic, strikethrough, true);
                        continue;

                    case "a":
                        var href = WebAddress(ctx.Root, node.GetAttributeValue("href", ""));
                        RenderNodes(ctx, node.ChildNodes, depth + 1, href ?? linkHref, preformatted, fontSize, weight, italic, strikethrough, monospace);
                        continue;

                    default:
                        RenderNodes(ctx, node.ChildNodes, depth + 1, linkHref, preformatted, fontSize, weight, italic, strikethrough, monospace);
                        continue;
                }
            }
        }

        private static Run CreateStyledRun(string text, double fontSize, FontWeight weight, bool italic, bool strikethrough, bool monospace)
        {
            var run = new Run { Text = text, FontSize = fontSize, FontWeight = weight };
            if (italic) run.FontStyle = FontStyle.Italic;
            if (strikethrough) run.Foreground = MutedBrush;
            if (monospace) run.FontFamily = new FontFamily("Consolas");
            return run;
        }

        private static void AddInline(RenderContext ctx, Inline inline, Uri linkHref)
        {
            var inlines = ctx.EnsureInlines();
            if (linkHref != null && ctx.OpenLink != null)
            {
                var hyper = new Hyperlink();
                hyper.Inlines.Add(inline);
                var target = linkHref;
                hyper.Click += (s, e) => ctx.OpenLink(target);
                inlines.Add(hyper);
            }
            else
            {
                inlines.Add(inline);
            }
        }

        private static void RenderBlockquote(RenderContext ctx, HtmlNode node, int depth, Uri linkHref)
        {
            var inner = new StackPanel();
            double quoteSize = Math.Max(13.0, ctx.BaseFontSize - 1.5);
            var childCtx = new RenderContext
            {
                Host = inner,
                Root = ctx.Root,
                OpenLink = ctx.OpenLink,
                OpenImage = ctx.OpenImage,
                BaseFontSize = quoteSize,
                BaseLineHeight = Math.Round(quoteSize * 1.5),
                NoImageMode = ctx.NoImageMode
            };
            RenderNodes(childCtx, node.ChildNodes, depth, linkHref, false, quoteSize, FontWeights.Normal);
            childCtx.FlushRichText();
            if (inner.Children.Count == 0) return;

            var border = new Border
            {
                Background = MetroColors.NeutralTile,
                BorderBrush = MetroColors.Accent,
                BorderThickness = new Thickness(3, 0, 0, 0),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 6, 0, 12),
                Child = inner
            };
            ctx.Host.Children.Add(border);
        }

        private static void RenderCodeBlock(RenderContext ctx, HtmlNode node)
        {
            var sb = new StringBuilder();
            CollectPlainText(node, sb);
            var code = sb.ToString().Trim('\r', '\n');
            if (code.Length == 0) return;

            var tb = new TextBlock
            {
                Text = code,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13.5,
                LineHeight = 20,
                Foreground = CodeTextBrush,
                IsTextSelectionEnabled = true,
                TextWrapping = TextWrapping.NoWrap
            };
            var sv = new ScrollViewer
            {
                HorizontalScrollMode = ScrollMode.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = tb
            };
            var inner = new Border
            {
                BorderBrush = MetroColors.AccentDark,
                BorderThickness = new Thickness(3, 0, 0, 0),
                Padding = new Thickness(14, 12, 14, 12),
                Child = sv
            };
            var border = new Border
            {
                Background = MetroColors.ChromeSurface,
                BorderBrush = CodeBorderBrush,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 6, 0, 12),
                Child = inner
            };
            ctx.Host.Children.Add(border);
        }

        private static bool ResolveImageUris(HtmlNode node, Uri root, out Uri displaySrc, out Uri fullSrc)
        {
            var rawSrc = WebAddress(root, node.GetAttributeValue("src", ""));
            var fileSrc = WebAddress(root, node.GetAttributeValue("file", ""));
            var origSrc = WebAddress(root, node.GetAttributeValue("data-original", ""));
            var zoomSrc = WebAddress(root, node.GetAttributeValue("zoomfile", ""));

            displaySrc = !IsPlaceholderImage(rawSrc) ? rawSrc
                : fileSrc ?? origSrc ?? zoomSrc ?? rawSrc;
            if (displaySrc == null)
            {
                fullSrc = null;
                return false;
            }
            fullSrc = zoomSrc ?? fileSrc ?? origSrc ?? displaySrc;
            return true;
        }

        private static void RenderImage(RenderContext ctx, HtmlNode node, Uri linkHref)
        {
            Uri displaySrc;
            Uri fullSrc;
            if (!ResolveImageUris(node, ctx.Root, out displaySrc, out fullSrc))
            {
                var alt = WebUtility.HtmlDecode(node.GetAttributeValue("alt", ""));
                if (!string.IsNullOrWhiteSpace(alt))
                {
                    AddInline(ctx, CreateStyledRun(alt, ctx.BaseFontSize, FontWeights.Normal, false, false, false), linkHref);
                }
                return;
            }

            if (IsSmallEmoji(node, displaySrc))
            {
                ctx.ApplyPendingBreaks();
                var emoji = new Image
                {
                    Source = new BitmapImage(displaySrc),
                    Width = 22,
                    Height = 22,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(2, 0, 2, -4)
                };
                ctx.EnsureInlines().Add(new InlineUIContainer { Child = emoji });
                return;
            }

            ctx.FlushRichText();

            var containerGrid = new Grid();
            var img = new Image
            {
                MaxWidth = 720,
                MaxHeight = 520,
                Stretch = Stretch.Uniform
            };
            var imgProgress = new ProgressBar
            {
                IsIndeterminate = true,
                Height = 2,
                VerticalAlignment = VerticalAlignment.Top,
                Visibility = Visibility.Collapsed
            };
            var fallback = new TextBlock
            {
                Text = "[图片加载失败，点击查看原图]",
                FontSize = 13.5,
                Foreground = MetroColors.AccentLink,
                Padding = new Thickness(10, 8, 10, 8),
                Visibility = Visibility.Collapsed
            };
            img.ImageOpened += (s, e) =>
            {
                imgProgress.IsIndeterminate = false;
                imgProgress.Visibility = Visibility.Collapsed;
            };
            img.ImageFailed += (s, e) =>
            {
                imgProgress.IsIndeterminate = false;
                imgProgress.Visibility = Visibility.Collapsed;
                img.Visibility = Visibility.Collapsed;
                fallback.Visibility = Visibility.Visible;
            };
            containerGrid.Children.Add(img);
            containerGrid.Children.Add(imgProgress);
            containerGrid.Children.Add(fallback);

            Border placeholder = null;
            bool loaded = !ctx.NoImageMode;
            if (loaded)
            {
                imgProgress.Visibility = Visibility.Visible;
                img.Source = new BitmapImage(displaySrc);
            }
            else
            {
                img.Visibility = Visibility.Collapsed;
                var infoRow = new StackPanel { Orientation = Orientation.Horizontal };
                infoRow.Children.Add(new SymbolIcon(Symbol.Pictures)
                {
                    Foreground = MetroColors.AccentLink,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
                var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                textStack.Children.Add(new TextBlock
                {
                    Text = "点击加载图片（无图省流）",
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = TextBrush
                });
                textStack.Children.Add(new TextBlock
                {
                    Text = displaySrc.Host,
                    FontSize = 12,
                    Foreground = MutedBrush
                });
                infoRow.Children.Add(textStack);
                placeholder = new Border
                {
                    Background = MetroColors.NeutralTile,
                    BorderBrush = MetroColors.Accent,
                    BorderThickness = new Thickness(4, 0, 0, 0),
                    Padding = new Thickness(14, 10, 16, 10),
                    Child = infoRow
                };
                containerGrid.Children.Add(placeholder);
            }

            var frame = new Border
            {
                Background = MetroColors.ChromeSurface,
                BorderBrush = CodeBorderBrush,
                BorderThickness = loaded ? new Thickness(1) : new Thickness(0),
                Margin = new Thickness(0, 6, 0, 12),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = containerGrid
            };
            var capturedDisplay = displaySrc;
            var capturedFull = fullSrc;
            var capturedLink = linkHref;
            frame.Tapped += (s, e) =>
            {
                if (!loaded)
                {
                    loaded = true;
                    if (placeholder != null) placeholder.Visibility = Visibility.Collapsed;
                    frame.BorderThickness = new Thickness(1);
                    imgProgress.IsIndeterminate = true;
                    imgProgress.Visibility = Visibility.Visible;
                    img.Visibility = Visibility.Visible;
                    img.Source = new BitmapImage(capturedDisplay);
                    return;
                }
                if (ctx.OpenImage != null) ctx.OpenImage(capturedFull, capturedLink);
                else if (ctx.OpenLink != null) ctx.OpenLink(capturedLink ?? capturedFull);
            };
            ctx.Host.Children.Add(frame);
        }

        private static void RenderTable(RenderContext ctx, HtmlNode tableNode, int depth, Uri linkHref)
        {
            var rows = tableNode.Descendants("tr")
                .Where(tr => tr.Ancestors("table").FirstOrDefault() == tableNode)
                .ToList();
            if (rows.Count == 0) return;

            int maxCols = rows.Max(r => r.ChildNodes.Count(c => c.Name == "td" || c.Name == "th"));
            if (rows.Count > 30 || maxCols <= 0 || maxCols > 8)
            {
                RenderNodes(ctx, tableNode.ChildNodes, depth, linkHref, false, 14.5, FontWeights.Normal);
                ctx.FlushRichText();
                return;
            }

            var grid = new Grid();
            for (int c = 0; c < maxCols; c++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            }
            for (int r = 0; r < rows.Count; r++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var cells = rows[r].ChildNodes.Where(n => n.Name == "td" || n.Name == "th").ToList();
                for (int c = 0; c < cells.Count && c < maxCols; c++)
                {
                    bool isHeader = cells[c].Name == "th";
                    var sb = new StringBuilder();
                    CollectPlainText(cells[c], sb);
                    var cellText = sb.ToString().Trim();
                    var cellBorder = new Border
                    {
                        Background = isHeader ? TableHeaderBrush : (r % 2 == 1 ? TableAltBrush : MetroColors.ChromeSurface),
                        BorderBrush = CodeBorderBrush,
                        BorderThickness = new Thickness(0, 0, 1, 1),
                        Padding = new Thickness(10, 6, 10, 6),
                        Child = new TextBlock
                        {
                            Text = cellText,
                            FontSize = 13.5,
                            FontWeight = isHeader ? FontWeights.SemiBold : FontWeights.Normal,
                            Foreground = TextBrush,
                            TextWrapping = TextWrapping.Wrap,
                            MaxWidth = 220
                        }
                    };
                    Grid.SetRow(cellBorder, r);
                    Grid.SetColumn(cellBorder, c);
                    grid.Children.Add(cellBorder);
                }
            }

            var sv = new ScrollViewer
            {
                HorizontalScrollMode = ScrollMode.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = grid
            };
            ctx.Host.Children.Add(new Border
            {
                BorderBrush = CodeBorderBrush,
                BorderThickness = new Thickness(1, 1, 0, 0),
                Margin = new Thickness(0, 6, 0, 10),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = sv
            });
        }
    }
}
