using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using Windows.Data.Json;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace DiscuzAssistant.Services
{
    /// <summary>接口调用异常（带论坛侧的可读消息）。</summary>
    public class DiscuzApiException : Exception
    {
        public DiscuzApiException(string message)
            : base(message)
        {
        }
    }

    /// <summary>
    /// Discuz! 手机版接口 (api/mobile/index.php, version=4) 客户端。
    ///
    /// 相比抓取网页版 HTML：
    ///  - 返回纯 JSON，体积小、解析快（加载更迅速）；
    ///  - 结构稳定，排版由应用本地渲染（更清晰）；
    ///  - Cookie 由 HttpBaseProtocolFilter 持有并结合 CookieVault 持久化（登录状态持久化）。
    /// </summary>
    public sealed class DiscuzApi : IDiscuzApi
    {
        private const int TimeoutSeconds = 18;

        private readonly string _base;
        private readonly HttpBaseProtocolFilter _filter;
        private readonly HttpClient _http;
        private bool _useDirect;

        /// <summary>是否已经切换到“绕过系统代理直连”模式。</summary>
        public bool UsingDirectMode { get { return _useDirect; } }

        public string BaseUrl { get { return _base; } }

        public string Host { get; private set; }

        /// <summary>最近一次响应里的 formhash（发帖/回帖必需）。</summary>
        public string FormHash { get; private set; }

        public string MemberUid { get; private set; }

        public string MemberName { get; private set; }

        public HttpBaseProtocolFilter Filter { get { return _filter; } }

        public DiscuzApi(string baseUrl)
        {
            _base = baseUrl.TrimEnd('/');
            Host = new Uri(_base + "/").Host;

            _filter = new HttpBaseProtocolFilter();
            try
            {
                _filter.AutomaticDecompression = true;
                _filter.CacheControl.ReadBehavior = HttpCacheReadBehavior.MostRecent;
            }
            catch
            {
                // 个别属性在某些 ROM 上可能不可用，忽略
            }
            CookieVault.Restore(_filter, Host);

            _http = new HttpClient(_filter);
            _http.DefaultRequestHeaders.UserAgent.TryParseAdd(
                "Mozilla/5.0 (compatible; DiscuzAssistant/1.0; Windows Phone 8.1)");
        }

        private Uri ApiUri(string module, string query)
        {
            var sb = new System.Text.StringBuilder(_base);
            sb.Append("/api/mobile/index.php?version=4&module=").Append(Uri.EscapeDataString(module));
            if (!string.IsNullOrEmpty(query))
            {
                sb.Append('&').Append(query);
            }
            return new Uri(sb.ToString());
        }

        /// <summary>
        /// 发起一次接口调用并返回完整 JSON；网络失败自动重试一次，超时 18 秒。
        /// </summary>
        public async Task<JsonObject> FetchAsync(
            string module,
            string query,
            bool post = false,
            IEnumerable<KeyValuePair<string, string>> form = null)
        {
            JsonObject result;
            try
            {
                result = await FetchOnceAsync(module, query, post, form);
            }
            catch (DiscuzApiException)
            {
                throw; // 论坛侧的错误不重试
            }
            catch (Exception)
            {
                if (!_useDirect)
                {
                    // 系统代理跑在本机回环地址上时（Clash/v2ray 等），
                    // 应用容器会被网络隔离挡住，导致所有请求“无法与服务器建立连接”。
                    // 这里自动切换为绕过系统代理直连再试。
                    _useDirect = true;
                    try
                    {
                        _filter.UseProxy = false;
                    }
                    catch
                    {
                    }
                }
                result = await FetchOnceAsync(module, query, post, form);
            }
            ApplyVariables(result);
            return result;
        }

        private async Task<JsonObject> FetchOnceAsync(
            string module,
            string query,
            bool post,
            IEnumerable<KeyValuePair<string, string>> form)
        {
            var uri = ApiUri(module, query);
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(TimeoutSeconds));

            HttpResponseMessage resp;
            if (post && form != null)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, uri);
                request.Content = new HttpFormUrlEncodedContent(form);
                resp = await _http.SendRequestAsync(request).AsTask(cts.Token);
            }
            else
            {
                resp = await _http.GetAsync(uri).AsTask(cts.Token);
            }

            using (resp)
            {
                if (!resp.IsSuccessStatusCode)
                {
                    throw new DiscuzApiException(string.Format(
                        CultureInfo.InvariantCulture, "服务器返回 {0}（{1}）", (int)resp.StatusCode, module));
                }
                var text = await resp.Content.ReadAsStringAsync().AsTask(cts.Token);
                return ParseResponse(text, module);
            }
        }

        private static JsonObject ParseResponse(string text, string module)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new DiscuzApiException("论坛没有返回数据，可能是接口未开启或网络异常。");
            }
            text = text.TrimStart('\uFEFF').Trim();

            JsonObject root;
            if (!JsonObject.TryParse(text, out root))
            {
                throw new DiscuzApiException("该论坛未开启 Discuz! 手机接口（api/mobile），无法读取。");
            }

            var variables = root.Obj("Variables");
            if (variables == null)
            {
                var msg = root.Obj("Message");
                var text2 = msg == null ? "" : msg.Str("messagestr");
                if (string.IsNullOrEmpty(text2))
                {
                    text2 = "接口返回异常（" + module + "）";
                }
                throw new DiscuzApiException(text2);
            }
            return root;
        }

        private void ApplyVariables(JsonObject root)
        {
            var vars = root.Obj("Variables");
            if (vars == null)
            {
                return;
            }
            FormHash = vars.Str("formhash", FormHash);
            MemberUid = vars.Str("member_uid", MemberUid);
            MemberName = vars.Str("member_username", MemberName);
        }

        // ---------------------------------------------------------------------
        // 论坛结构
        // ---------------------------------------------------------------------

        /// <summary>首页板块树（forumindex）。</summary>
        public async Task<List<Board>> GetForumIndexAsync()
        {
            var root = await FetchAsync("forumindex", null);
            return ParseForumIndex(root.Obj("Variables"));
        }

        /// <summary>解析 forumindex 的 Variables（网络与磁盘缓存共用）。</summary>
        public static List<Board> ParseForumIndex(JsonObject vars)
        {
            var all = new List<JsonObject>();
            CollectForums(vars.Arr("forumlist"), all);

            var boards = new List<Board>();
            var seen = new HashSet<string>();
            foreach (var o in all)
            {
                var fid = o.Str("fid");
                if (string.IsNullOrEmpty(fid) || !seen.Add(fid))
                {
                    continue;
                }
                boards.Add(new Board
                {
                    Fid = fid,
                    Name = o.Str("name"),
                    Type = o.Str("type", "forum"),
                    ParentFid = o.Str("fup"),
                    Description = o.Str("description"),
                    Threads = o.Int("threads"),
                    Posts = o.Int("posts"),
                    TodayPosts = o.Int("todayposts")
                });
            }

            // 层级深度（子板块缩进展示）
            var byId = new Dictionary<string, Board>();
            foreach (var b in boards)
            {
                byId[b.Fid] = b;
            }
            foreach (var b in boards)
            {
                var depth = 0;
                var p = b.ParentFid;
                while (!string.IsNullOrEmpty(p) && byId.ContainsKey(p) && depth < 4)
                {
                    depth++;
                    p = byId[p].ParentFid;
                }
                b.Depth = depth;
            }
            return boards;
        }

        private static void CollectForums(JsonArray arr, List<JsonObject> into)
        {
            foreach (var o in arr.Items())
            {
                into.Add(o);
                // 部分版本把子板块嵌在 forumlist 字段里
                var sub = o.Obj("forumlist");
                if (sub != null)
                {
                    var subArr = sub.Arr("forumlist");
                    if (subArr != null)
                    {
                        CollectForums(subArr, into);
                    }
                    else
                    {
                        into.Add(sub);
                    }
                }
            }
        }

        /// <summary>板块帖子列表（forumdisplay）。</summary>
        public async Task<BoardThreads> GetThreadsAsync(string fid, int page, int perPage = 0)
        {
            var q = "fid=" + Uri.EscapeDataString(fid) + "&page=" + page.ToString(CultureInfo.InvariantCulture);
            if (perPage > 0)
            {
                q += "&tpp=" + perPage.ToString(CultureInfo.InvariantCulture);
            }
            var root = await FetchAsync("forumdisplay", q);
            var vars = root.Obj("Variables");

            var forum = vars.Obj("forum");
            var result = new BoardThreads
            {
                ForumName = forum != null ? forum.Str("name") : "",
                ThreadsCount = forum != null ? forum.Int("threads") : 0,
                PerPage = vars.Int("tpp", 20)
            };
            if (result.PerPage <= 0)
            {
                result.PerPage = 20;
            }

            foreach (var o in vars.Arr("forum_threadlist").Items())
            {
                var t = new ThreadItem
                {
                    Tid = o.Str("tid"),
                    Subject = o.Str("subject"),
                    Author = o.Str("author"),
                    AuthorId = o.Str("authorid"),
                    Replies = o.Int("replies"),
                    Views = o.Int("views"),
                    Dateline = o.Str("dateline").FromUnix(),
                    LastPost = o.Str("lastpost").FromUnix(),
                    IsTop = o.Int("displayorder") > 0,
                    IsDigest = o.Int("digest") > 0
                };
                if (!string.IsNullOrEmpty(t.Tid))
                {
                    result.Threads.Add(t);
                }
            }
            return result;
        }

        /// <summary>帖子详情（thread）。</summary>
        public async Task<ThreadDetail> GetThreadAsync(string tid, int page, int perPage = 0)
        {
            var q = "tid=" + Uri.EscapeDataString(tid) + "&page=" + page.ToString(CultureInfo.InvariantCulture);
            if (perPage > 0)
            {
                q += "&ppp=" + perPage.ToString(CultureInfo.InvariantCulture);
            }
            var root = await FetchAsync("thread", q);
            var vars = root.Obj("Variables");

            var th = vars.Obj("thread");
            var forum = vars.Obj("forum");
            var detail = new ThreadDetail
            {
                Tid = tid,
                Subject = th.Str("subject"),
                Author = th.Str("author"),
                Replies = th.Int("replies"),
                Views = th.Int("views"),
                Dateline = th.Str("dateline").FromUnix(),
                ForumName = forum != null ? forum.Str("name") : th.Str("forumname"),
                Page = page,
                PerPage = vars.Int("ppp", 10),
                FormHash = FormHash
            };
            if (detail.PerPage <= 0)
            {
                detail.PerPage = 10;
            }
            // 楼层数 = 主楼 + 回复数
            var total = detail.Replies + 1;
            detail.PageCount = Math.Max(1, (total + detail.PerPage - 1) / detail.PerPage);

            int floorBase = (page - 1) * detail.PerPage;
            var posts = vars.Arr("postlist").Items();
            for (int i = 0; i < posts.Count; i++)
            {
                var o = posts[i];
                var post = new PostItem
                {
                    Pid = o.Str("pid"),
                    Subject = o.Str("subject"),
                    Author = o.Str("author"),
                    AuthorId = o.Str("authorid"),
                    Avatar = o.Str("avatar", null),
                    Time = o.Str("dateline").FromUnix(),
                    Floor = floorBase + i + 1,
                    Html = o.Str("message"),
                    IsOp = o.Str("first") == "1"
                };
                detail.Posts.Add(post);
            }
            return detail;
        }

        // ---------------------------------------------------------------------
        // 账号
        // ---------------------------------------------------------------------

        /// <summary>登录（成功后 Cookie 自动进入 HttpBaseProtocolFilter）。</summary>
        public async Task<LoginResult> LoginAsync(string username, string password, string questionId, string answer)
        {
            var form = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("username", username ?? ""),
                new KeyValuePair<string, string>("password", password ?? ""),
                new KeyValuePair<string, string>("cookietime", "2592000"),
                new KeyValuePair<string, string>("questionid", string.IsNullOrEmpty(questionId) ? "0" : questionId),
                new KeyValuePair<string, string>("answer", answer ?? "")
            };

            var root = await FetchAsync("login", "loginsubmit=yes", true, form);
            var msg = root.Obj("Message");
            var val = msg.Str("messageval");
            var succeed = val == "login_succeed" || (MemberUid != null && MemberUid != "0");

            var result = new LoginResult
            {
                Succeed = succeed,
                Message = msg.Str("messagestr", succeed ? "登录成功" : "登录失败")
            };
            if (succeed)
            {
                result.Profile = await GetProfileAsync();
                CookieVault.Save(_filter, Host);
            }
            return result;
        }

        /// <summary>读取当前登录用户资料（profile）。</summary>
        public async Task<UserProfile> GetProfileAsync()
        {
            var root = await FetchAsync("profile", null);
            var vars = root.Obj("Variables");
            var space = vars.Obj("space");

            var uid = space.Str("uid", MemberUid);
            if (string.IsNullOrEmpty(uid) || uid == "0")
            {
                return null;
            }
            return new UserProfile
            {
                Uid = uid,
                Username = space.Str("username", MemberName),
                Avatar = space.Str("avatar", null),
                GroupTitle = space.Str("grouptitle"),
                Credits = space.Str("credits"),
                Posts = space.Str("posts")
            };
        }

        /// <summary>退出登录并清空该站点的持久化 Cookie。</summary>
        public async Task<string> LogoutAsync()
        {
            string message;
            try
            {
                var root = await FetchAsync("logout", "confirm=yes");
                var msg = root.Obj("Message");
                message = msg.Str("messagestr", "已退出登录");
            }
            catch (Exception ex)
            {
                message = "退出请求失败：" + ex.Message;
            }

            // 清空该站点全部 Cookie（domain 可能是 .host 或 host）
            foreach (var scheme in new[] { "http", "https" })
            {
                try
                {
                    var cookies = _filter.CookieManager.GetCookies(new Uri(scheme + "://" + Host + "/"));
                    foreach (HttpCookie c in cookies)
                    {
                        _filter.CookieManager.DeleteCookie(c);
                    }
                }
                catch
                {
                }
            }
            CookieVault.Clear(Host);
            SiteStateStore.Clear(Host);
            MemberUid = "0";
            MemberName = "";
            return message;
        }

        /// <summary>未读短消息数（checknewpm），失败返回 -1。</summary>
        public async Task<int> CheckNewPmAsync()
        {
            try
            {
                var root = await FetchAsync("checknewpm", null);
                var vars = root.Obj("Variables");
                var n = vars.Int("newpmcount", -1);
                if (n < 0)
                {
                    n = vars.Int("newpm", -1);
                }
                return n;
            }
            catch
            {
                return -1;
            }
        }

        // ---------------------------------------------------------------------
        // 发帖 / 回帖
        // ---------------------------------------------------------------------

        /// <summary>回复主题。成功返回 null，失败返回错误消息。</summary>
        public async Task<string> SendReplyAsync(string tid, string message)
        {
            var form = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("tid", tid),
                new KeyValuePair<string, string>("message", message),
                new KeyValuePair<string, string>("formhash", FormHash ?? "")
            };
            var root = await FetchAsync("sendreply", null, true, form);
            var msg = root.Obj("Message");
            var val = msg.Str("messageval");
            if (val == "post_reply_succeed" || val == "reply_succeed" || val == "post_reply_succeed_hidden")
            {
                return null;
            }
            return msg.Str("messagestr", "回复失败，请检查是否登录。");
        }

        /// <summary>发表新主题。成功返回 null，失败返回错误消息。</summary>
        public async Task<string> SendThreadAsync(string fid, string subject, string message)
        {
            var form = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("fid", fid),
                new KeyValuePair<string, string>("subject", subject),
                new KeyValuePair<string, string>("message", message),
                new KeyValuePair<string, string>("formhash", FormHash ?? "")
            };
            var root = await FetchAsync("newthread", null, true, form);
            var msg = root.Obj("Message");
            var val = msg.Str("messageval");
            if (val == "post_newthread_succeed" || val == "post_newthread_succeed_hidden")
            {
                return null;
            }
            return msg.Str("messagestr", "发帖失败，请检查是否登录。");
        }

        public void Dispose()
        {
            try
            {
                _http.Dispose();
                _filter.Dispose();
            }
            catch
            {
            }
        }
    }
}
