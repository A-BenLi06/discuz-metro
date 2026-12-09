using System;
using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace DiscuzAssistant.Helpers
{
    internal static class PostBody
    {
        public static void Render(RichTextBlock target, string html, Uri root, Action<Uri> open)
        {
            target.Blocks.Clear();
            var document = new HtmlDocument();
            document.LoadHtml(html ?? "");
            var paragraph = new Paragraph();
            foreach (var node in document.DocumentNode.ChildNodes)
                Append(paragraph.Inlines, node, root, open, 0, false, false);
            target.Blocks.Add(paragraph);
        }

        private static Uri WebAddress(Uri root, string value)
        {
            Uri uri;
            return !string.IsNullOrWhiteSpace(value) && Uri.TryCreate(root, WebUtility.HtmlDecode(value), out uri)
                && (uri.Scheme == "https" || uri.Scheme == "http") ? uri : null;
        }

        private static void Append(InlineCollection inlines, HtmlNode node, Uri root, Action<Uri> open, int depth, bool inLink, bool preformatted)
        {
            if (depth > 64 || node.NodeType == HtmlNodeType.Comment) return;
            if (node.NodeType == HtmlNodeType.Text)
            {
                var text = WebUtility.HtmlDecode(((HtmlTextNode)node).Text);
                if (!preformatted) text = Regex.Replace(text, @"[\t\n\r ]+", " ");
                if (text.Length != 0) inlines.Add(new Run { Text = text });
                return;
            }
            var children = inlines;
            bool block = false;
            Span span = null;
            switch (node.Name)
            {
                case "script": case "style": case "iframe": case "object": case "head": return;
                case "br": inlines.Add(new LineBreak()); return;
                case "p": case "div": case "ul": case "ol": case "tr": block = true; break;
                case "li": block = true; inlines.Add(new Run { Text = "• " }); break;
                case "blockquote": block = true; inlines.Add(new Run { Text = "│ " }); span = new Italic(); break;
                case "h1": case "h2": case "h3": block = true; span = new Bold(); break;
                case "b": case "strong": span = new Bold(); break;
                case "i": case "em": span = new Italic(); break;
                case "pre": preformatted = true; block = true; goto case "code";
                case "code": span = new Span { FontFamily = new FontFamily("Consolas") }; break;
                case "td": case "th": inlines.Add(new Run { Text = "  " }); break;
                case "a":
                    var link = WebAddress(root, node.GetAttributeValue("href", ""));
                    if (link != null && !inLink)
                    {
                        var hyperlink = new Hyperlink();
                        hyperlink.Click += (sender, args) => open(link);
                        span = hyperlink;
                        inLink = true;
                    }
                    break;
                case "img":
                    var src = WebAddress(root, node.GetAttributeValue("src", ""));
                    if (src != null && !inLink)
                    {
                        var image = new Image { Source = new BitmapImage(src), MaxWidth = 280, MaxHeight = 240, Stretch = Stretch.Uniform };
                        image.Tapped += (sender, args) => open(src);
                        inlines.Add(new InlineUIContainer { Child = image });
                    }
                    else inlines.Add(new Run { Text = node.GetAttributeValue("alt", Strings.Get("ImageLink")) });
                    return;
            }
            if (span != null) { inlines.Add(span); children = span.Inlines; }
            foreach (var child in node.ChildNodes) Append(children, child, root, open, depth + 1, inLink, preformatted);
            if (block) inlines.Add(new LineBreak());
        }
    }
}
