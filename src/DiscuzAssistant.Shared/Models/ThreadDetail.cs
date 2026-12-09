using System;
using System.Collections.Generic;

namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 帖子详情（含楼层列表与分页信息）。
    /// </summary>
    public class ThreadDetail
    {
        public string Tid { get; set; }

        public string Subject { get; set; }

        public string ForumName { get; set; }

        public string Author { get; set; }

        public int Replies { get; set; }

        public int Views { get; set; }

        public DateTime Dateline { get; set; }

        public int Page { get; set; }

        public int PerPage { get; set; }

        public int PageCount { get; set; }

        public string FormHash { get; set; }

        public List<PostItem> Posts { get; set; }

        public ThreadDetail()
        {
            Posts = new List<PostItem>();
        }
    }
}
