namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 每个站点的登录快照（随应用持久化，下次启动立即显示登录状态，无需等网络）。
    /// Cookie 本体由 CookieVault 持久化，这里只是 UI 状态。
    /// </summary>
    public class SiteState
    {
        public string Host { get; set; }

        public string Uid { get; set; }

        public string Username { get; set; }

        public string FormHash { get; set; }

        public string Avatar { get; set; }

        public bool LoggedIn { get; set; }
    }
}
