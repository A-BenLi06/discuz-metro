using System.Globalization;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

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

        public string CategoryName { get; set; }

        public bool ShowCategoryInPreview { get; set; }

        public string Description { get; set; }

        public int Threads { get; set; }

        public int Posts { get; set; }

        public int TodayPosts { get; set; }

        public string IconUrl { get; set; }

        public bool IconIsDarkReady { get; set; }

        public string ColorHex { get; set; }

        public string Initial
        {
            get
            {
                var n = (Name ?? "").Trim();
                return n.Length == 0 ? "?" : StringInfo.GetNextTextElement(n);
            }
        }

        public bool IconNeedsLightBacking
        {
            get { return !IconIsDarkReady; }
        }

        public Brush FallbackBrush
        {
            get
            {
                if (!string.IsNullOrEmpty(ColorHex))
                {
                    var hex = ColorHex.Trim().TrimStart('#');
                    if (hex.Length == 6)
                    {
                        bool valid = true;
                        for (int i = 0; i < 6; i++)
                        {
                            char c = hex[i];
                            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                            {
                                valid = false;
                                break;
                            }
                        }
                        if (valid)
                        {
                            return AppPalette.Brush("#" + hex);
                        }
                    }
                }
                return MetroColors.NeutralTile;
            }
        }

        public double IconBoxSize
        {
            get { return Depth > 0 ? 32.0 : 38.0; }
        }

        public double IconFallbackFontSize
        {
            get { return Depth > 0 ? 15.0 : 17.0; }
        }

        public bool IsGroup
        {
            get { return Type == "group"; }
        }

        /// <summary>层级深度（用于子板块缩进展示）。</summary>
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
            get { return string.Format("主题 {0} · 帖子 {1}", NumFmt.Compact(Threads), NumFmt.Compact(Posts)); }
        }

        /// <summary>首页预览用统计文本（重名子板块时附带所属分区）。</summary>
        public string PreviewStats
        {
            get
            {
                if (ShowCategoryInPreview && !string.IsNullOrEmpty(CategoryName))
                {
                    return CategoryName + " · " + Stats;
                }
                return Stats;
            }
        }

        /// <summary>今日徽标文本。</summary>
        public string TodayText
        {
            get { return string.Format("今日 {0}", NumFmt.Compact(TodayPosts)); }
        }

        public Visibility TodayVisibility
        {
            get { return TodayPosts > 0 ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility DescriptionVisibility
        {
            get { return !string.IsNullOrWhiteSpace(Description) ? Visibility.Visible : Visibility.Collapsed; }
        }

        public string TodayNumberText
        {
            get { return "+" + NumFmt.Compact(TodayPosts); }
        }

        public Thickness SubBoardPadding
        {
            get { return Depth > 0 ? new Thickness(16, 0, 0, 0) : new Thickness(0); }
        }

        public Visibility SubBoardLineVisibility
        {
            get { return Depth > 0 ? Visibility.Visible : Visibility.Collapsed; }
        }
    }
}
