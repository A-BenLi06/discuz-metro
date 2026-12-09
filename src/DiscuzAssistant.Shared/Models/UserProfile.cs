namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 登录用户资料。
    /// </summary>
    public class UserProfile
    {
        public string Uid { get; set; }

        public string Username { get; set; }

        /// <summary>头像地址（相对或绝对）。</summary>
        public string Avatar { get; set; }

        public string GroupTitle { get; set; }

        public string Credits { get; set; }

        public string Posts { get; set; }

        public int NewPmCount { get; set; }
    }
}
