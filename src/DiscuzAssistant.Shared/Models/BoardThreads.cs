using System.Collections.Generic;

namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 板块帖子列表（forumdisplay 结果）。
    /// </summary>
    public class BoardThreads
    {
        public string ForumName { get; set; }

        public int ThreadsCount { get; set; }

        public bool IsLastPage { get; set; }

        public int PerPage { get; set; }

        public List<ThreadItem> Threads { get; set; }

        public BoardThreads()
        {
            Threads = new List<ThreadItem>();
        }
    }
}
