using System;
using System.Collections.Generic;
using DiscuzAssistant.Helpers;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 帖子列表项。
    /// </summary>
    public class ThreadItem
    {
        private static readonly SolidColorBrush ActiveReplyBrush = new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush MutedReplyBrush = new SolidColorBrush(Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF));

        public string Tid { get; set; }

        public string Subject { get; set; }

        public string Author { get; set; }

        public string AuthorId { get; set; }

        public int Replies { get; set; }

        public int Views { get; set; }

        public DateTime Dateline { get; set; }

        public DateTime LastPost { get; set; }

        /// <summary>置顶帖。</summary>
        public bool IsTop { get; set; }

        /// <summary>精彩/热门帖（精华）。</summary>
        public bool IsDigest { get; set; }

        /// <summary>所属板块名（聚合视图使用）。</summary>
        public string ForumName { get; set; }

        /// <summary>所属站点主机（聚合视图使用）。</summary>
        public string Host { get; set; }

        public SolidColorBrush SiteColorBrush { get; set; }

        public bool IsSaved { get; set; }

        public Visibility RemoveVisibility
        {
            get { return IsSaved ? Visibility.Visible : Visibility.Collapsed; }
        }

        /// <summary>作者/时间/热度一行摘要。</summary>
        public string Meta
        {
            get
            {
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(Author)) parts.Add(Author);
                var rel = TimeFmt.Relative(Dateline);
                if (!string.IsNullOrEmpty(rel)) parts.Add(rel);
                parts.Add("回复 " + NumFmt.Compact(Replies));
                if (Views > 0) parts.Add("查看 " + NumFmt.Compact(Views));
                return string.Join(" · ", parts);
            }
        }

        /// <summary>主题中心摘要（自动跳过缺失字段）。</summary>
        public string LibraryMeta
        {
            get
            {
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(ForumName)) parts.Add(ForumName);
                if (!string.IsNullOrEmpty(Author)) parts.Add(Author);
                var rel = TimeFmt.Relative(Dateline);
                if (!string.IsNullOrEmpty(rel)) parts.Add(rel);
                if (Replies > 0) parts.Add("回复 " + NumFmt.Compact(Replies));
                return string.Join(" · ", parts);
            }
        }

        public string ReplyCountText
        {
            get { return NumFmt.Compact(Replies); }
        }

        public Visibility ReplyColumnVisibility
        {
            get { return Replies > 0 || Views > 0 ? Visibility.Visible : Visibility.Collapsed; }
        }

        public SolidColorBrush ReplyAccentBrush
        {
            get { return Replies >= 20 ? MetroColors.AccentLink : (Replies > 0 ? ActiveReplyBrush : MutedReplyBrush); }
        }

        public string CompactMeta
        {
            get
            {
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(Author)) parts.Add(Author);
                var rel = TimeFmt.Relative(Dateline);
                if (!string.IsNullOrEmpty(rel)) parts.Add(rel);
                if (Views > 0) parts.Add("查看 " + NumFmt.Compact(Views));
                return string.Join(" · ", parts);
            }
        }

        public string LibraryCompactMeta
        {
            get
            {
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(ForumName)) parts.Add(ForumName);
                if (!string.IsNullOrEmpty(Author)) parts.Add(Author);
                var rel = TimeFmt.Relative(Dateline);
                if (!string.IsNullOrEmpty(rel)) parts.Add(rel);
                return string.Join(" · ", parts);
            }
        }

        /// <summary>置顶/精华徽标文本。</summary>
        public string Badge
        {
            get { return IsTop ? "置顶" : (IsDigest ? "精华" : ""); }
        }

        public SolidColorBrush BadgeBrush
        {
            get { return IsTop ? MetroColors.Accent : MetroColors.AccentDark; }
        }

        public Visibility BadgeVisibility
        {
            get { return IsTop || IsDigest ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Thickness BadgeMargin
        {
            get { return new Thickness(0, 0, 8, 0); }
        }
    }
}
