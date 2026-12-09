using System;

namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 帖子正文的一个楼层。
    /// </summary>
    public class PostItem
    {
        public string Byline { get { return "#" + Floor + "   " + Author + "   " + Helpers.TimeFmt.Relative(Time); } }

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
