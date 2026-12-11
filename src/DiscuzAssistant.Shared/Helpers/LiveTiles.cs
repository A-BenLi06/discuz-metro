using System;
using System.Collections.Generic;
using System.Linq;
using DiscuzAssistant.Models;
using DiscuzAssistant.ViewModels;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// Windows 8.1 / WP 8.1 原生动态磁贴（轮播队列）与应用角标更新器。
    /// </summary>
    internal static class LiveTiles
    {
        public static void Clear()
        {
            try
            {
                TileUpdateManager.CreateTileUpdaterForApplication().Clear();
            }
            catch
            {
            }
            try
            {
                BadgeUpdateManager.CreateBadgeUpdaterForApplication().Clear();
            }
            catch
            {
            }
        }

        public static void UpdateFromSessions(IEnumerable<ForumSession> sessions, int bookmarkCount)
        {
            if (!ReadingPrefs.LiveTileEnabled)
            {
                Clear();
                return;
            }
            try
            {
                var list = sessions != null ? sessions.ToList() : new List<ForumSession>();
                var updater = TileUpdateManager.CreateTileUpdaterForApplication();
                updater.EnableNotificationQueue(true);
                updater.Clear();

                int slides = 0;
                int totalToday = 0;
                foreach (var s in list)
                {
                    totalToday += s.Boards.Sum(b => b.TodayPosts);
                    var hero = s.HeroBoard;
                    var summary = s.SummaryText;
                    string body = hero != null
                        ? (string.IsNullOrEmpty(summary) ? hero.DisplayName : hero.DisplayName + " · " + summary)
                        : (string.IsNullOrEmpty(summary) ? s.AccountSummary : summary);
                    string squareText = s.Site.Name + "\n" + (hero != null ? hero.DisplayName : s.LoggedInText);

                    if (slides < 3 && s.Boards.Count > 0)
                    {
                        var xml = BuildMergedTileXml(s.Site.Name, body, squareText);
                        if (xml != null)
                        {
                            updater.Update(new TileNotification(xml));
                            slides++;
                        }
                    }

                    if (SecondaryTiles.IsSitePinned(s.Host))
                    {
                        UpdateSingleSecondaryTile(SecondaryTiles.SiteTileId(s.Host), s.Site.Name, body, squareText);
                    }
                }

                if (bookmarkCount > 0)
                {
                    var savedBody = string.Format("已收藏 {0} 个主题", bookmarkCount);
                    var xml = BuildMergedTileXml("我的收藏", savedBody, "我的收藏\n" + savedBody);
                    if (xml != null)
                    {
                        updater.Update(new TileNotification(xml));
                    }
                }

                UpdateBadgeCount(totalToday > 0 ? totalToday : bookmarkCount);
            }
            catch
            {
            }
        }

        public static void UpdateFromLatest(IEnumerable<ThreadItem> latestThreads, int bookmarkCount)
        {
            if (!ReadingPrefs.LiveTileEnabled || latestThreads == null) return;
            try
            {
                var top = latestThreads.Take(4).ToList();
                if (top.Count == 0) return;

                var updater = TileUpdateManager.CreateTileUpdaterForApplication();
                updater.EnableNotificationQueue(true);
                updater.Clear();

                foreach (var item in top)
                {
                    var heading = string.IsNullOrEmpty(item.ForumName) ? "最新主题" : item.ForumName;
                    var subject = item.Subject ?? "";
                    var xml = BuildMergedTileXml(heading, subject, string.Format("[{0}] {1}", heading, subject));
                    if (xml != null)
                    {
                        updater.Update(new TileNotification(xml));
                    }
                }

                if (bookmarkCount > 0)
                {
                    var savedBody = string.Format("已收藏 {0} 个主题", bookmarkCount);
                    var xml = BuildMergedTileXml("我的收藏", savedBody, "我的收藏\n" + savedBody);
                    if (xml != null)
                    {
                        updater.Update(new TileNotification(xml));
                    }
                }
            }
            catch
            {
            }
        }

        public static void UpdateBoardSecondaryTile(string host, string fid, string boardName, string siteName, IList<ThreadItem> threads)
        {
            if (!ReadingPrefs.LiveTileEnabled || threads == null || threads.Count == 0) return;
            if (!SecondaryTiles.IsBoardPinned(host, fid)) return;

            try
            {
                var tileId = SecondaryTiles.BoardTileId(host, fid);
                var updater = TileUpdateManager.CreateTileUpdaterForSecondaryTile(tileId);
                updater.EnableNotificationQueue(true);
                updater.Clear();

                var heading = string.IsNullOrEmpty(boardName) ? siteName : boardName;
                foreach (var t in threads.Take(3))
                {
                    var subj = t.Subject ?? "";
                    var xml = BuildMergedTileXml(heading, subj, heading + "\n" + subj);
                    if (xml != null)
                    {
                        updater.Update(new TileNotification(xml));
                    }
                }
            }
            catch
            {
            }
        }

        private static void UpdateSingleSecondaryTile(string tileId, string heading, string body, string squareText)
        {
            try
            {
                var updater = TileUpdateManager.CreateTileUpdaterForSecondaryTile(tileId);
                updater.Clear();
                var xml = BuildMergedTileXml(heading, body, squareText);
                if (xml != null)
                {
                    updater.Update(new TileNotification(xml));
                }
            }
            catch
            {
            }
        }

        private static void UpdateBadgeCount(int count)
        {
            try
            {
                var badgeUpdater = BadgeUpdateManager.CreateBadgeUpdaterForApplication();
                if (count <= 0)
                {
                    badgeUpdater.Clear();
                    return;
                }
                var badgeXml = BadgeUpdateManager.GetTemplateContent(BadgeTemplateType.BadgeNumber);
                var badgeEl = badgeXml.SelectSingleNode("/badge") as XmlElement;
                if (badgeEl != null)
                {
                    badgeEl.SetAttribute("value", count.ToString());
                    badgeUpdater.Update(new BadgeNotification(badgeXml));
                }
            }
            catch
            {
            }
        }

        private static XmlDocument BuildMergedTileXml(string wideHeading, string wideBody, string squareBody)
        {
            try
            {
                var wideXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileWide310x150Text09);
                var wideTexts = wideXml.GetElementsByTagName("text");
                if (wideTexts.Length >= 2)
                {
                    wideTexts[0].InnerText = wideHeading ?? "";
                    wideTexts[1].InnerText = wideBody ?? "";
                }

                var squareXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileSquare150x150Text04);
                var squareTexts = squareXml.GetElementsByTagName("text");
                if (squareTexts.Length >= 1)
                {
                    squareTexts[0].InnerText = squareBody ?? wideHeading ?? "";
                }

                var visual = wideXml.GetElementsByTagName("visual").Item(0);
                var squareBinding = squareXml.GetElementsByTagName("binding").Item(0);
                if (visual != null && squareBinding != null)
                {
                    visual.AppendChild(wideXml.ImportNode(squareBinding, true));
                }
                return wideXml;
            }
            catch
            {
                return null;
            }
        }
    }
}
