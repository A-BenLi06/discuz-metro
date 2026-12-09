using System;

using Windows.UI.Xaml;

namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 帖子列表项。
    /// </summary>
    public class ThreadItem
    {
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

        /// <summary>作者/时间/热度一行摘要。</summary>
        public string Meta
        {
            get
            {
                return string.Format(
                    "{0} · {1} · 回复 {2} · 查看 {3}",
                    Author,
                    Helpers.TimeFmt.Relative(Dateline),
                    Replies,
                    Views);
            }
        }

        /// <summary>置顶/精华徽标文本。</summary>
        public string Badge
        {
            get { return IsTop ? "置顶" : (IsDigest ? "精" : ""); }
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
