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

        public string ForumIconUrl { get; set; }

        public bool ForumIconIsDarkReady { get; set; }

        public string ForumColorHex { get; set; }

        public List<Board> SubBoards { get; set; }

        public List<ThreadItem> Threads { get; set; }

        public BoardThreads()
        {
            SubBoards = new List<Board>();
            Threads = new List<ThreadItem>();
        }
    }
}
