using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using Windows.Data.Json;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace DiscuzAssistant.ViewModels
{
    /// <summary>
    /// 一个站点的会话状态：接口服务、板块缓存、登录态（登录状态持久化）。
    /// </summary>
    public class ForumSession : ObservableBase
    {
        private bool _isLoading;
        private string _status;
        private UserProfile _profile;
        private bool _loggedIn;

        public ForumSite Site { get; private set; }

        public IForumProvider Api { get; private set; }

        public ObservableCollection<Board> Boards { get; private set; }

        /// <summary>Hub 瓦片区展示的代表性板块（非分组，最多 8 个）。</summary>
        public ObservableCollection<Board> BoardTiles { get; private set; }

        /// <summary>瓦片区宽度（两行布局，随条数收缩）。</summary>
        public double TilesWidth { get; private set; }

        public ForumSession(ForumSite site) : this(site, null)
        {
        }

        public ForumSession(ForumSite site, IForumProvider api)
        {
            Site = site;
            Api = api ?? (site.Engine == ForumEngine.Discourse ? (IForumProvider)new DiscourseApi(site.BaseUrl) : new DiscuzApi(site.BaseUrl));
            Boards = new ObservableCollection<Board>();
            BoardTiles = new ObservableCollection<Board>();
            TilesWidth = 260;

            // 立即从本地恢复登录快照，启动即显示（无需等网络）
            var st = SiteStateStore.Load(Site.StorageKey);
            if (st != null && st.LoggedIn && (!(Api is DiscourseApi) || ((DiscourseApi)Api).HasKey))
            {
                _loggedIn = true;
                _profile = new UserProfile { Uid = st.Uid, Username = st.Username, Avatar = st.Avatar };
            }
        }

        public string Host
        {
            get { return Site.StorageKey; }
        }

        public bool IsLoading
        {
            get { return _isLoading; }
            private set { Set(ref _isLoading, value); Raise("LoadingVisibility"); }
        }

        public string Status
        {
            get { return _status; }
            private set { Set(ref _status, value); Raise("StatusVisibility"); }
        }

        public UserProfile Profile
        {
            get { return _profile; }
            private set { Set(ref _profile, value); }
        }

        public bool LoggedIn
        {
            get { return _loggedIn && (!(Api is DiscourseApi) || ((DiscourseApi)Api).HasKey); }
            private set { Set(ref _loggedIn, value); Raise("LoggedInText"); Raise("AccountSummary"); }
        }

        public string LoggedInText
        {
            get { return LoggedIn ? "已登录 " + (_profile != null ? _profile.Username : "") : "未登录"; }
        }

        public string Initial
        {
            get { return System.Globalization.StringInfo.GetNextTextElement(Site.Name.Length == 0 ? Site.Host : Site.Name); }
        }

        public string AccountSummary { get { return Site.Host + " · " + LoggedInText; } }

        public string HostText
        {
            get { return Site.Host; }
        }

        public string SummaryText
        {
            get
            {
                var today = Boards.Sum(b => b.TodayPosts);
                var threads = Boards.Sum(b => b.Threads);
                if (threads <= 0)
                {
                    return "";
                }
                if (Site.Engine == ForumEngine.Discourse)
                    return string.Format(Strings.Get("ForumTopicSummary"), threads);
                return string.Format("今日 {0} 帖 · 主题 {1}", today, threads);
            }
        }

        public string ColorHex
        {
            get { return AppPalette.Colors[Site.ColorIndex % AppPalette.Colors.Length]; }
        }

        public SolidColorBrush ColorBrush
        {
            get { return AppPalette.Brush(ColorHex); }
        }

        public Visibility StatusVisibility
        {
            get { return string.IsNullOrEmpty(Status) ? Visibility.Collapsed : Visibility.Visible; }
        }

        public Visibility LoadingVisibility
        {
            get { return IsLoading ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility HasBoardsVisibility
        {
            get { return BoardTiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed; }
        }

        /// <summary>
        /// 加载板块树：先吃磁盘缓存（秒开），再从网络刷新。
        /// </summary>
        private Task _loading;

        public Task LoadAsync(bool forceRefresh)
        {
            return _loading != null && !_loading.IsCompleted ? _loading : (_loading = LoadCoreAsync(forceRefresh));
        }

        private async Task LoadCoreAsync(bool forceRefresh)
        {
            if (_isLoading)
            {
                return;
            }
            IsLoading = true;
            try
            {
                if (!forceRefresh)
                {
                    var cached = await SiteCache.LoadAsync(Host);
                    if (cached != null)
                    {
                        ApplyBoards(cached);
                        Status = null;
                        if (await SiteCache.IsFreshAsync(Host)) return;
                    }
                }

                try
                {
                    var boards = await Api.GetForumIndexAsync();
                    ApplyBoards(boards);
                    await SiteCache.SaveAsync(Host, boards);
                    UpdateLoginState();
                    Status = null;
                }
                catch (Exception ex)
                {
                    Status = Boards.Count == 0 ? "加载失败：" + ex.Message : null;
                }
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void ApplyBoards(System.Collections.Generic.IList<Board> boards)
        {
            Boards.Clear();
            foreach (var b in boards)
            {
                Boards.Add(b);
            }

            // Hub 瓦片：非分组板块取前 8 个（skill：每节 3-8 个代表性条目）
            BoardTiles.Clear();
            var tiles = boards.Where(b => !b.IsGroup).Take(8);
            foreach (var b in tiles)
            {
                BoardTiles.Add(b);
            }
            var columns = Math.Min(4, (BoardTiles.Count + 1) / 2);
            TilesWidth = Math.Max(260, columns * 260);
            Raise("TilesWidth");
            Raise("SummaryText");
            Raise("HasBoardsVisibility");
        }

        /// <summary>forumindex 响应里的 member_uid 就是登录态；同步快照到磁盘。</summary>
        public void UpdateLoginState()
        {
            var discourse = Api as DiscourseApi;
            if (discourse != null && discourse.HasKey && Api.MemberUid == null) return;
            var uid = Api.MemberUid;
            if (!string.IsNullOrEmpty(uid) && uid != "0")
            {
                _loggedIn = true;
                if (_profile == null || _profile.Uid != uid)
                {
                    Profile = new UserProfile { Uid = uid, Username = Api.MemberName };
                }
                else if (!string.IsNullOrEmpty(Api.MemberName))
                {
                    Profile.Username = Api.MemberName;
                }
                SiteStateStore.Save(Host, Profile, null);
            }
            else
            {
                if (_loggedIn)
                {
                    Set(ref _loggedIn, false, "LoggedInText");
                    SiteStateStore.Clear(Host);
                }
            }
            Raise("LoggedInText"); Raise("AccountSummary");
        }

        /// <summary>登录成功后调用。</summary>
        public void SetProfile(UserProfile profile)
        {
            Profile = profile;
            LoggedIn = profile != null;
            SiteStateStore.Save(Host, Profile, null);
        }

        public void ClearProfile()
        {
            Profile = null;
            LoggedIn = false;
            SiteStateStore.Clear(Host);
        }

        public async Task RemoveLocalDataAsync()
        {
            if (_loading != null) await _loading;
            var discourse = Api as DiscourseApi;
            if (discourse != null) discourse.ForgetKey();
            var discuz = Api as DiscuzApi;
            if (discuz != null) discuz.ClearLocalSession();
            Dispose();
            await SiteCache.ClearAsync(Host);
            SiteStateStore.Clear(Host);
            await BookmarkStore.RemoveSiteAsync(Site.Id);
        }

        public void Dispose()
        {
            Api.Dispose();
        }
    }

    /// <summary>Metro 调色板（站点标识色）。</summary>
    public static class AppPalette
    {
        public static readonly string[] Colors =
        {
            "#2672EC", "#00ABA9", "#A200FF", "#D80073",
            "#F09609", "#00A300", "#E51400", "#7E3878"
        };

        private static readonly System.Collections.Generic.Dictionary<string, SolidColorBrush> Cache =
            new System.Collections.Generic.Dictionary<string, SolidColorBrush>();

        public static SolidColorBrush Brush(string hex)
        {
            lock (Cache)
            {
                SolidColorBrush b;
                if (Cache.TryGetValue(hex, out b))
                {
                    return b;
                }
                b = new SolidColorBrush(Parse(hex));
                Cache[hex] = b;
                return b;
            }
        }

        public static Color Parse(string hex)
        {
            hex = hex.TrimStart('#');
            byte r = 0, g = 0, bl = 0;
            if (hex.Length >= 6)
            {
                r = byte.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber);
                g = byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber);
                bl = byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber);
            }
            return Color.FromArgb(255, r, g, bl);
        }
    }
}
