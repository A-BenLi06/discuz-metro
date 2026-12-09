using Windows.UI.Xaml;

namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 论坛板块（分类 group / 普通板块 forum / 子板块 sub）。
    /// </summary>
    public class Board
    {
        public string Fid { get; set; }

        public string Name { get; set; }

        /// <summary>group / forum / sub。</summary>
        public string Type { get; set; }

        public string ParentFid { get; set; }

        public string Description { get; set; }

        public int Threads { get; set; }

        public int Posts { get; set; }

        public int TodayPosts { get; set; }

        public bool IsGroup
        {
            get { return Type == "group"; }
        }

        /// <summary>层级深度（用于缩进展示）。</summary>
        public int Depth { get; set; }

        /// <summary>展示名（子板块缩进标记）。</summary>
        public string DisplayName
        {
            get
            {
                if (IsGroup)
                {
                    return Name;
                }
                return Depth > 0 ? "└ " + Name : Name;
            }
        }

        /// <summary>统计行文本。</summary>
        public string Stats
        {
            get { return string.Format("主题 {0} · 帖子 {1}", Threads, Posts); }
        }

        /// <summary>今日徽标文本。</summary>
        public string TodayText
        {
            get { return string.Format("今日 {0}", TodayPosts); }
        }

        public Visibility TodayVisibility
        {
            get { return TodayPosts > 0 ? Visibility.Visible : Visibility.Collapsed; }
        }
    }
}
