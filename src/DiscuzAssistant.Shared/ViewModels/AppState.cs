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
        private static readonly List<ForumSite> Sites = new List<ForumSite>();

        public static ObservableCollection<ForumSession> Sessions { get; private set; }

        /// <summary>聚合视图用的自引用对象（供 {Binding Sessions} 使用）。</summary>
        public static OverviewViewModel Overview { get; private set; }

        public static bool Ready { get; private set; }

        /// <summary>站点列表变化后置位，通知聚合首页重建 Hub 区块。</summary>
        public static bool SectionsDirty { get; set; }

        static AppState()
        {
            Sessions = new ObservableCollection<ForumSession>();
            Overview = new OverviewViewModel();
        }

        public static async Task InitializeAsync()
        {
            if (Ready)
            {
                return;
            }
            Ready = true;

            var sites = await ForumStore.LoadAsync();
            foreach (var s in sites)
            {
                if (s.Id == null)
                {
                    s.Id = ForumStore.NormalizeUrl(s.BaseUrl) ?? s.BaseUrl;
                }
                Sites.Add(s);
                Sessions.Add(new ForumSession(s));
            }
            Overview.Sessions = Sessions;
        }

        public static ForumSession Find(string host)
        {
            return Sessions.FirstOrDefault(x => x.Host == host);
        }

        /// <summary>
        /// 校验并添加一个论坛（用 forumindex 接口验证确实是可用 Discuz! 站点）。
        /// </summary>
        public static async Task<ForumSession> AddSiteAsync(string url, string name)
        {
            var normalized = ForumStore.NormalizeUrl(url);
            if (normalized == null)
            {
                throw new DiscuzApiException("网址无效，请输入论坛首页地址，例如 bbs.pcbeta.com");
            }
            if (Sites.Any(x => string.Equals(x.Id, normalized, StringComparison.OrdinalIgnoreCase)))
            {
                throw new DiscuzApiException("这个论坛已经在列表里了。");
            }

            string host;
            try
            {
                host = new Uri(normalized).Host;
            }
            catch
            {
                throw new DiscuzApiException("网址无效。");
            }

            var site = new ForumSite
            {
                Id = normalized,
                BaseUrl = normalized,
                Name = string.IsNullOrWhiteSpace(name) ? host : name.Trim(),
                ColorIndex = Sites.Count % AppPalette.Colors.Length,
                AddedAt = DateTime.Now
            };

            // 先验证接口可用（同时预热缓存）
            var session = new ForumSession(site);
            var boards = await session.Api.GetForumIndexAsync();
            if (boards.Count == 0)
            {
                session.Dispose();
                throw new DiscuzApiException("未能读取该论坛的板块，可能未开启 Discuz! 手机接口。");
            }

            Sites.Add(site);
            Sessions.Add(session);
            Overview.Sessions = Sessions;
            await ForumStore.SaveAsync(Sites);
            return session;
        }

        public static async Task RemoveSiteAsync(string host)
        {
            var session = Find(host);
            if (session == null)
            {
                return;
            }
            Sites.RemoveAll(x => x.Host == host);
            Sessions.Remove(session);
            Overview.Sessions = Sessions;

            session.Dispose();
            await SiteCache.ClearAsync(host);
            CookieVault.Clear(host);
            SiteStateStore.Clear(host);
            await ForumStore.SaveAsync(Sites);
        }

        public static async Task MoveAsync(string host, int delta)
        {
            var idx = Sites.FindIndex(x => x.Host == host);
            var target = idx + delta;
            if (idx < 0 || target < 0 || target >= Sites.Count)
            {
                return;
            }
            var site = Sites[idx];
            Sites.RemoveAt(idx);
            Sites.Insert(target, site);

            // 同步会话集合顺序
            var s = Sessions.First(x => x.Host == host);
            var oldIdx = Sessions.IndexOf(s);
            Sessions.RemoveAt(oldIdx);
            Sessions.Insert(target, s);
            Overview.Sessions = Sessions;

            await ForumStore.SaveAsync(Sites);
        }

        public static async Task RenameAsync(string host, string newName)
        {
            var site = Sites.FirstOrDefault(x => x.Host == host);
            if (site == null || string.IsNullOrWhiteSpace(newName))
            {
                return;
            }
            site.Name = newName.Trim();
            var session = Find(host);
            if (session != null)
            {
                session.Site.Name = site.Name;
            }
            await ForumStore.SaveAsync(Sites);
        }

        public static Task SaveAsync()
        {
            return ForumStore.SaveAsync(Sites);
        }
    }

    /// <summary>聚合视图对象（Hub 第一区绑定用）。</summary>
    public class OverviewViewModel
    {
        public ObservableCollection<ForumSession> Sessions { get; set; }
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
