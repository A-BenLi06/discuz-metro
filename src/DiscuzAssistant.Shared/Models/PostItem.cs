using System;
using System.Globalization;
using DiscuzAssistant.Helpers;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 帖子正文的一个楼层。
    /// </summary>
    public class PostItem
    {
        public string FloorText { get { return "#" + Floor; } }

        public string TimeText { get { return TimeFmt.Relative(Time); } }

        public string FloorLabel
        {
            get
            {
                var t = TimeText;
                return string.IsNullOrEmpty(t) ? FloorText : FloorText + " · " + t;
            }
        }

        public string AuthorInitial
        {
            get
            {
                if (string.IsNullOrEmpty(Author)) return "?";
                return StringInfo.GetNextTextElement(Author).ToUpperInvariant();
            }
        }

        public SolidColorBrush AvatarBrush
        {
            get { return IsOp ? MetroColors.Accent : MetroColors.RegularAvatar; }
        }

        public Visibility OpVisibility
        {
            get { return IsOp ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility PostSubjectVisibility
        {
            get { return !IsOp && !string.IsNullOrWhiteSpace(Subject) ? Visibility.Visible : Visibility.Collapsed; }
        }

        public string Pid { get; set; }

        public string Subject { get; set; }

        public string Author { get; set; }

        public string AuthorId { get; set; }

        /// <summary>头像地址（部分版本的接口才提供）。</summary>
        public string Avatar { get; set; }

        public DateTime Time { get; set; }

        public int Floor { get; set; }

        /// <summary>待解析的正文 HTML。</summary>
        public string Html { get; set; }

        /// <summary>是否楼主。</summary>
        public bool IsOp { get; set; }
    }
}
