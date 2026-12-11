using System;
using System.Threading.Tasks;
using DiscuzAssistant.Models;
using DiscuzAssistant.Pages;
using DiscuzAssistant.ViewModels;
using Windows.Foundation;
using Windows.UI.Popups;
using Windows.UI.StartScreen;
using Windows.UI.Xaml;

namespace DiscuzAssistant.Helpers
{
    /// <summary>
    /// 开始屏幕次级磁贴（Pin to Start）及深层启动参数路由。
    /// </summary>
    internal static class SecondaryTiles
    {
        public static string SiteTileId(string host)
        {
            return "site_" + StableHash(host);
        }

        public static string BoardTileId(string host, string fid)
        {
            return "board_" + StableHash((host ?? "") + "|" + (fid ?? ""));
        }

        public static bool IsSitePinned(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            try
            {
                return SecondaryTile.Exists(SiteTileId(host));
            }
            catch
            {
                return false;
            }
        }

        public static bool IsBoardPinned(string host, string fid)
        {
            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(fid)) return false;
            try
            {
                return SecondaryTile.Exists(BoardTileId(host, fid));
            }
            catch
            {
                return false;
            }
        }

        public static Task<bool> ToggleSitePinAsync(ForumSession session, FrameworkElement anchor)
        {
            if (session == null) return Task.FromResult(false);
            var id = SiteTileId(session.Host);
            var args = "site|" + Uri.EscapeDataString(session.Host);
            return TogglePinCoreAsync(id, session.Site.Name, args, session.ColorHex, anchor, true);
        }

        public static Task<bool> ToggleBoardPinAsync(ForumSession session, string fid, string boardName, FrameworkElement anchor)
        {
            if (session == null || string.IsNullOrEmpty(fid)) return Task.FromResult(false);
            var id = BoardTileId(session.Host, fid);
            var display = string.IsNullOrWhiteSpace(boardName) ? session.Site.Name : boardName.Trim();
            var args = "board|" + Uri.EscapeDataString(session.Host) + "|" + Uri.EscapeDataString(fid) + "|" + Uri.EscapeDataString(display);
            return TogglePinCoreAsync(id, display, args, session.ColorHex, anchor, false);
        }

        private static async Task<bool> TogglePinCoreAsync(string tileId, string displayName, string arguments, string colorHex, FrameworkElement anchor, bool refreshLiveTiles)
        {
            if (SecondaryTile.Exists(tileId))
            {
                var existing = new SecondaryTile(tileId);
#if WINDOWS_APP
                bool deleted = anchor != null
                    ? await existing.RequestDeleteForSelectionAsync(GetElementRect(anchor), Placement.Below)
                    : await existing.RequestDeleteAsync();
#else
                bool deleted = await existing.RequestDeleteAsync();
#endif
                return !deleted;
            }

            var squareLogo = new Uri("ms-appx:///Assets/Logo.png");
            var tile = new SecondaryTile(tileId, displayName, arguments, squareLogo, TileSize.Square150x150);
            tile.VisualElements.Wide310x150Logo = new Uri("ms-appx:///Assets/WideLogo.png");
            tile.VisualElements.ShowNameOnSquare150x150Logo = true;
            tile.VisualElements.ShowNameOnWide310x150Logo = true;
            tile.VisualElements.ForegroundText = ForegroundText.Light;
            tile.VisualElements.BackgroundColor = AppPalette.Parse(colorHex);

#if WINDOWS_APP
            bool pinned = anchor != null
                ? await tile.RequestCreateForSelectionAsync(GetElementRect(anchor), Placement.Below)
                : await tile.RequestCreateAsync();
#else
            bool pinned = await tile.RequestCreateAsync();
#endif
            if (pinned && refreshLiveTiles)
            {
                LiveTiles.UpdateFromSessions(AppState.Sessions, AppState.Overview.BookmarkCount);
            }
            return pinned;
        }

        public static async Task HandleLaunchArgumentsAsync(string arguments)
        {
            if (string.IsNullOrWhiteSpace(arguments)) return;
            var parts = arguments.Split('|');
            if (parts.Length < 2) return;

            await AppState.InitializeAsync();
            var kind = parts[0];
            var host = Uri.UnescapeDataString(parts[1]);
            var session = AppState.Find(host);
            if (session == null)
            {
                Banner.Queue("该论坛已被移除，无法打开。", BannerKind.Error);
                return;
            }

            if (kind == "site")
            {
                Nav.Go(typeof(BoardsPage), new SiteNavArgs { Host = host });
            }
            else if (kind == "board" && parts.Length >= 3)
            {
                var fid = Uri.UnescapeDataString(parts[2]);
                var name = parts.Length >= 4 ? Uri.UnescapeDataString(parts[3]) : "";
                Nav.Go(typeof(ThreadsPage), new BoardNavArgs { Host = host, Fid = fid, Name = name });
            }
            else if (kind == "thread" && parts.Length >= 3)
            {
                var tid = Uri.UnescapeDataString(parts[2]);
                var subject = parts.Length >= 4 ? Uri.UnescapeDataString(parts[3]) : "";
                Nav.Go(typeof(ThreadPage), new ThreadNavArgs { Host = host, Tid = tid, Subject = subject });
            }
        }

        private static Rect GetElementRect(FrameworkElement element)
        {
            var transform = element.TransformToVisual(null);
            var point = transform.TransformPoint(new Point(0, 0));
            return new Rect(point, new Size(element.ActualWidth, element.ActualHeight));
        }

        private static string StableHash(string input)
        {
            ulong hash = 14695981039346656037UL;
            if (!string.IsNullOrEmpty(input))
            {
                for (int i = 0; i < input.Length; i++)
                {
                    hash ^= input[i];
                    hash *= 1099511628211UL;
                }
            }
            return hash.ToString("x16");
        }
    }
}
