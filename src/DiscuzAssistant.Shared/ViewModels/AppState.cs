using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;

namespace DiscuzAssistant.ViewModels
{
    /// <summary>
    /// 全局状态：论坛站点集合与其会话。所有页面通过它取数据。
    /// </summary>
    public static class AppState
    {
        private static readonly System.Threading.SemaphoreSlim Changes = new System.Threading.SemaphoreSlim(1, 1);
        private static IEnumerable<ForumSite> Sites { get { return Sessions.Select(s => s.Site); } }
        private static Task _initializing;

        public static ObservableCollection<ForumSession> Sessions { get; private set; }

        /// <summary>聚合视图用的自引用对象（供 {Binding Sessions} 使用）。</summary>
        public static OverviewViewModel Overview { get; private set; }

        public static bool Ready { get; private set; }

        /// <summary>站点列表变化后置位，通知聚合首页重建 Hub 区块。</summary>
        public static bool SectionsDirty { get; set; }

        /// <summary>新帖发表后置位（格式：Host|Fid），通知板块帖子列表刷新。</summary>
        public static string ThreadsDirtyKey { get; set; }

        static AppState()
        {
            Sessions = new ObservableCollection<ForumSession>();
            Overview = new OverviewViewModel();
        }

        public static Task InitializeAsync()
        {
            if (_initializing == null || _initializing.IsFaulted) _initializing = LoadSitesAsync();
            return _initializing;
        }

        private static async Task LoadSitesAsync()
        {
            var loaded = (await ForumStore.LoadAsync()).Select(s => new ForumSession(s)).ToList();
            foreach (var session in loaded) Sessions.Add(session);
            Overview.Sessions = Sessions;
            Overview.NotifySiteCountChanged();
            Ready = true;
        }

        public static ForumSession Find(string host)
        {
            return Sessions.FirstOrDefault(x => x.Host == host);
        }

        /// <summary>
        /// 校验并添加一个论坛（用 forumindex 接口验证确实是可用 Discuz! 站点）。
        /// </summary>
        public static async Task<ForumSession> AddSiteAsync(string url, string name, ForumEngine engine)
        {
            var normalized = ForumStore.NormalizeUrl(url);
            if (normalized == null)
            {
                throw new DiscuzApiException("网址无效，请输入论坛首页地址，例如 bbs.pcbeta.com");
            }
            var site = new ForumSite
            {
                Id = normalized,
                Engine = engine,
                BaseUrl = normalized,
                Name = string.IsNullOrWhiteSpace(name) ? new Uri(normalized).Host : name.Trim(),
                ColorIndex = Sessions.Count % AppPalette.Colors.Length,
                AddedAt = DateTime.Now
            };

            // 先验证接口可用（同时预热缓存）
            var session = new ForumSession(site);
            try
            {
                await session.LoadAsync(true);
                if (session.Status != null) throw new DiscuzApiException(session.Status);
                await ChangeSitesAsync(async () =>
                {
                    if (Sites.Any(s => s.Id == normalized)) throw new DiscuzApiException(Strings.Get("DuplicateSite"));
                    await ForumStore.SaveAsync(Sites.Concat(new[] { site }));
                    Sessions.Add(session);
                });
                return session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }

        private static async Task ChangeSitesAsync(Func<Task> change)
        {
            await Changes.WaitAsync();
            try { await change(); SectionsDirty = true; Overview.NotifySiteCountChanged(); }
            finally { Changes.Release(); }
        }

        public static Task RemoveSiteAsync(string key)
        {
            return ChangeSitesAsync(async () =>
            {
                var session = Find(key);
                if (session == null) return;
                await ForumStore.SaveAsync(Sites.Where(site => site != session.Site));
                Sessions.Remove(session);
                await session.RemoveLocalDataAsync();
            });
        }

        public static Task MoveAsync(string key, int delta)
        {
            return ChangeSitesAsync(async () =>
            {
                var session = Find(key);
                int from = Sessions.IndexOf(session), to = from + delta;
                if (from < 0 || to < 0 || to >= Sessions.Count) return;
                var ordered = Sites.ToList();
                ordered.RemoveAt(from);
                ordered.Insert(to, session.Site);
                await ForumStore.SaveAsync(ordered);
                Sessions.Move(from, to);
            });
        }

        public static Task RenameAsync(string key, string name)
        {
            return ChangeSitesAsync(async () =>
            {
                var session = Find(key);
                if (session == null || string.IsNullOrWhiteSpace(name)) return;
                var previous = session.Site.Name;
                session.Site.Name = name.Trim();
                try { await ForumStore.SaveAsync(Sites); }
                catch { session.Site.Name = previous; throw; }
            });
        }

        public static async Task PersistSiteIconAsync(ForumSite site, string iconUrl)
        {
            if (site == null || string.Equals(site.IconUrl, iconUrl, StringComparison.Ordinal))
            {
                return;
            }
            site.IconUrl = iconUrl;
            await Changes.WaitAsync();
            try
            {
                if (Sites.Contains(site))
                {
                    await ForumStore.SaveAsync(Sites);
                }
            }
            catch
            {
            }
            finally
            {
                Changes.Release();
            }
        }

        public static async Task ClearSiteIconsAsync()
        {
            await Changes.WaitAsync();
            try
            {
                foreach (var s in Sites)
                {
                    s.IconUrl = null;
                }
                await ForumStore.SaveAsync(Sites);
            }
            catch
            {
            }
            finally
            {
                Changes.Release();
            }
        }
    }

    /// <summary>聚合视图对象（Hub 第一区绑定用）。</summary>
    public class OverviewViewModel : ObservableBase
    {
        public ObservableCollection<ForumSession> Sessions { get; set; }

        public int BookmarkCount { get; private set; }

        public string SiteCountText
        {
            get { return Sessions != null && Sessions.Count > 0 ? Sessions.Count.ToString() : ""; }
        }

        public string BookmarkCountText
        {
            get { return BookmarkCount > 0 ? BookmarkCount.ToString() : ""; }
        }

        public string LatestSubtitle
        {
            get
            {
                return Sessions != null && Sessions.Count > 0
                    ? string.Format("{0} 个论坛 · 全站搜索", Sessions.Count)
                    : "聚合最新 · 全站搜索";
            }
        }

        public string SavedSubtitle
        {
            get
            {
                return BookmarkCount > 0
                    ? string.Format("已收藏 {0} 个主题", BookmarkCount)
                    : "本机离线收藏";
            }
        }

        public void NotifySiteCountChanged()
        {
            Raise("SiteCountText");
            Raise("LatestSubtitle");
        }

        public async Task RefreshCountsAsync()
        {
            try
            {
                var list = await BookmarkStore.ListAsync();
                BookmarkCount = list != null ? list.Count : 0;
            }
            catch
            {
                BookmarkCount = 0;
            }
            Raise("BookmarkCountText");
            Raise("SavedSubtitle");
            Raise("SiteCountText");
            Raise("LatestSubtitle");
            LiveTiles.UpdateFromSessions(Sessions, BookmarkCount);
        }
    }

    /// <summary>板块分组（板块树页面用）。</summary>
    public class GroupViewModel
    {
        public string Key { get; set; }

        public ObservableCollection<Board> Items { get; private set; }

        public GroupViewModel(string key)
        {
            Key = key;
            Items = new ObservableCollection<Board>();
        }
    }
}
