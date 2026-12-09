using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;

namespace DiscuzAssistant.Services
{
    /// <summary>
    /// 把接口返回的帖子正文渲染成排版清晰的暗色 Metro 风格 HTML（thread 页 WebView 使用）。
    /// </summary>
    public static class HtmlComposer
    {
        private const string Accent = "#2672EC";

        private static readonly Regex ScriptRx = new Regex(
            @"<script[^>]*>.*?</script>|<script[^>]*/>", RegexOptions.IgnoreCase | RegexOptions.Singleline);

        private static readonly Regex FrameRx = new Regex(
            @"<iframe[^>]*>.*?</iframe>|<iframe[^>]*/>|<object[^>]*>.*?</object>|<embed[^>]*/?>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        private static readonly Regex InlineHandlerRx = new Regex(
            @"\son[a-z]+\s*=\s*(?:""[^""]*""|'[^']*'|[^\s>]+)", RegexOptions.IgnoreCase);

        private static readonly Regex UrlAttrRx = new Regex(
            @"(src|href)\s*=\s*(""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase);

        public static string ComposeThread(ThreadDetail detail, string baseUrl)
        {
            var sb = new StringBuilder(4096);
            sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\" /><style>");
            sb.Append(Css);
            sb.Append("</style></head><body>");

            sb.Append("<div class=\"t\">").Append(Enc(detail.Subject)).Append("</div>");
            var meta = new StringBuilder();
            if (!string.IsNullOrEmpty(detail.ForumName))
            {
                meta.Append(Enc(detail.ForumName)).Append(" · ");
            }
            meta.Append(detail.Views).Append(" 次查看 · ").Append(detail.Replies).Append(" 回复 · 第 ")
                .Append(detail.Page).Append("/").Append(detail.PageCount).Append(" 页");
            sb.Append("<div class=\"meta\">").Append(meta).Append("</div>");

            foreach (var p in detail.Posts)
            {
                sb.Append("<div class=\"post").Append(p.IsOp ? " op" : "").Append("\">");
                sb.Append("<div class=\"hd\">");
                sb.Append("<span class=\"av\">").Append(Enc(Initial(p.Author))).Append("</span>");
                sb.Append("<span class=\"au\">").Append(Enc(p.Author)).Append("</span>");
                if (p.IsOp)
                {
                    sb.Append("<span class=\"tag\">楼主</span>");
                }
                sb.Append("<span class=\"fl\">#").Append(p.Floor).Append("</span>");
                sb.Append("<span class=\"tm\">").Append(Enc(TimeFmt.Relative(p.Time))).Append("</span>");
                sb.Append("</div>");
                if (!string.IsNullOrEmpty(p.Subject) && !p.IsOp)
                {
                    sb.Append("<div class=\"ps\">").Append(Enc(p.Subject)).Append("</div>");
                }
                sb.Append("<div class=\"msg\">").Append(Sanitize(p.Html, baseUrl)).Append("</div>");
                sb.Append("</div>");
            }

            sb.Append("<div class=\"nav\">— 已加载第 ").Append(detail.Page)
              .Append(" / ").Append(detail.PageCount).Append(" 页 —</div>");

            sb.Append("<script>document.addEventListener('click',function(e){var a=e.target;");
            sb.Append("while(a&&a.tagName!=='A'){a=a.parentElement;}");
            sb.Append("if(a){e.preventDefault();window.external.notify('link:'+a.href);}},false);</script>");
            sb.Append("</body></html>");
            return sb.ToString();
        }

        private static string Initial(string author)
        {
            if (string.IsNullOrEmpty(author))
            {
                return "?";
            }
            return author.Substring(0, 1).ToUpperInvariant();
        }

        /// <summary>去脚本/去内联事件/相对链接转绝对。</summary>
        public static string Sanitize(string html, string baseUrl)
        {
            if (string.IsNullOrEmpty(html))
            {
                return "<p class=\"muted\">（无内容）</p>";
            }
            html = ScriptRx.Replace(html, "");
            html = FrameRx.Replace(html, "");
            html = InlineHandlerRx.Replace(html, "");
            html = UrlAttrRx.Replace(
                html,
                match =>
                {
                    var attr = match.Groups[1].Value;
                    var url = match.Groups[3].Success ? match.Groups[3].Value : match.Groups[4].Value;
                    return attr + "=\"" + Enc(Resolve(baseUrl, url)) + "\"";
                });
            return html;
        }

        private static string Resolve(string baseUrl, string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return url;
            }
            var lower = url.Trim().ToLowerInvariant();
            if (lower.StartsWith("http://") || lower.StartsWith("https://") ||
                lower.StartsWith("data:") || lower.StartsWith("mailto:") ||
                lower.StartsWith("#") || lower.StartsWith("javascript:"))
            {
                return url;
            }
            try
            {
                var baseUri = new Uri(baseUrl.TrimEnd('/') + "/");
                if (lower.StartsWith("//"))
                {
                    return baseUri.Scheme + ":" + url;
                }
                return new Uri(baseUri, url).AbsoluteUri;
            }
            catch
            {
                return url;
            }
        }

        private static string Enc(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return "";
            }
            return System.Net.WebUtility.HtmlEncode(s);
        }

        private const string Css = @"
body{margin:0;padding:14px 16px 48px;background:#1d1d1d;color:#f1f1f1;
font-family:'Segoe UI','Microsoft YaHei',sans-serif;font-size:15px;line-height:1.7;word-wrap:break-word;}
.t{font-size:21px;font-weight:300;line-height:1.4;color:#fff;margin-bottom:2px;}
.meta{color:#8f8f8f;font-size:12px;margin-bottom:16px;}
.post{background:#272727;margin-bottom:12px;padding:12px 14px;border-left:4px solid " + Accent + @";}
.post.op{border-left-color:#f09609;}
.hd{margin-bottom:8px;color:#8f8f8f;font-size:12px;overflow:hidden;}
.av{display:inline-block;width:24px;height:24px;line-height:24px;text-align:center;
background:" + Accent + @";color:#fff;margin-right:8px;font-size:13px;vertical-align:middle;}
.op .av{background:#f09609;}
.au{color:#fff;font-size:14px;margin-right:10px;vertical-align:middle;}
.tag{background:#f09609;color:#fff;font-size:11px;padding:1px 5px;margin-right:10px;vertical-align:middle;}
.fl{float:right;color:#6f6f6f;}
.tm{float:right;color:#6f6f6f;margin-right:10px;}
.ps{font-weight:600;margin-bottom:6px;color:#ddd;}
.msg img{max-width:100%;height:auto;}
.msg a{color:#5ca8ff;text-decoration:none;}
.msg blockquote{margin:8px 0;padding:8px 12px;background:#1d1d1d;border-left:3px solid #555;
color:#bbb;font-size:14px;}
.msg pre{background:#1d1d1d;padding:10px;overflow-x:auto;font-family:Consolas,monospace;font-size:13px;}
.muted{color:#777;}
.nav{color:#6f6f6f;text-align:center;padding:14px 0 4px;font-size:12px;}";
    }
}
