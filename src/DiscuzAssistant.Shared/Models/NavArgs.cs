namespace DiscuzAssistant.Models
{
    /// <summary>站点级页面导航参数。</summary>
    public class SiteNavArgs
    {
        public string Host { get; set; }

        public bool ReturnOnSuccess { get; set; }

        public string Hint { get; set; }
    }

    /// <summary>板块帖子列表页导航参数。</summary>
    public class BoardNavArgs
    {
        public string Host { get; set; }

        public string Fid { get; set; }

        public string Name { get; set; }

        public string IconUrl { get; set; }

        public bool IconIsDarkReady { get; set; }

        public string ColorHex { get; set; }
    }

    /// <summary>帖子详情页导航参数。</summary>
    public class ThreadNavArgs
    {
        public string Host { get; set; }

        public string Tid { get; set; }

        public string Subject { get; set; }
    }

    /// <summary>发帖页导航参数。</summary>
    public class NewThreadNavArgs
    {
        public string Host { get; set; }

        public string Fid { get; set; }

        public string ForumName { get; set; }
    }
}
