using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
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
    ///  - 持久 Cookie 由系统 HTTP Cookie 容器管理。
    /// </summary>
    public sealed class DiscuzApi : IDiscuzApi
    {
        private const int TimeoutSeconds = 18;

        private readonly string _base;
        private readonly HttpBaseProtocolFilter _filter;
        private readonly HttpClient _http;
        private HttpClient _direct;
        private bool _preferDirect;
        private HttpClient Client { get { return _preferDirect ? _direct : _http; } }
        public string BaseUrl { get { return _base; } }

        public string Host { get; private set; }

        /// <summary>最近一次响应里的 formhash（发帖/回帖必需）。</summary>
        public string FormHash { get; private set; }

        public string MemberUid { get; private set; }

        public string MemberName { get; private set; }

        public HttpBaseProtocolFilter Filter { get { return _filter; } }

        public DiscuzApi(string baseUrl) : this(baseUrl, null) { }

        internal DiscuzApi(string baseUrl, IHttpFilter transport)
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
            CookieVault.Migrate(_filter, Host);

            _http = new HttpClient(transport ?? _filter);
            _http.DefaultRequestHeaders.UserAgent.TryParseAdd(
                "DiscuzAssistant/" + global::Windows.ApplicationModel.Package.Current.Id.Version.Major.ToString(CultureInfo.InvariantCulture));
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
        /// 请求论坛 JSON，在同一次操作中更新会话状态。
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
                result = await FetchOnceAsync(Client, module, query, post, form);
            }
            catch (Exception ex) when (!post && !_preferDirect && !(ex is DiscuzApiException))
            {
                if (_direct == null)
                {
                    var filter = new HttpBaseProtocolFilter { UseProxy = false, AutomaticDecompression = true };
                    filter.CacheControl.ReadBehavior = HttpCacheReadBehavior.MostRecent;
                    _direct = new HttpClient(filter);
                }
                result = await FetchOnceAsync(_direct, module, query, false, null);
                _preferDirect = true;
            }
            ApplyVariables(result);
            return result;
        }

        private async Task<JsonObject> FetchOnceAsync(
            HttpClient client,
            string module,
            string query,
            bool post,
            IEnumerable<KeyValuePair<string, string>> form)
        {
            var uri = ApiUri(module, query);
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(TimeoutSeconds)))
            using (var request = new HttpRequestMessage(post ? HttpMethod.Post : HttpMethod.Get, uri))
            {
                if (form != null) request.Content = new HttpFormUrlEncodedContent(form);
                using (var resp = await client.SendRequestAsync(request).AsTask(cts.Token))
                {
                    if (!resp.IsSuccessStatusCode) throw new DiscuzApiException(
                        string.Format(CultureInfo.InvariantCulture, "HTTP {0} ({1})", (int)resp.StatusCode, module));
                    var text = await resp.Content.ReadAsStringAsync().AsTask(cts.Token);
                    return ParseResponse(text, module);
                }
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
            var vars = root.Obj("Variables");
            if (vars.Arr("forumlist") == null) throw new DiscuzApiException(vars == null ? Strings.Get("InvalidResponse") : root.Obj("Message").Str("messagestr", Strings.Get("InvalidResponse")));
            return ParseForumIndex(vars);
        }

        /// <summary>解析 forumindex 的 Variables（网络与磁盘缓存共用）。</summary>
        public static List<Board> ParseForumIndex(JsonObject vars)
        {
            var all = new List<JsonObject>();
            CollectForums(vars.Arr("forumlist"), all);

            var boards = new List<Board>();
            var parents = new Dictionary<string, string>();
            foreach (var category in vars.Arr("catlist").Items())
            {
                var group = new Board { Fid = category.Str("fid"), Name = category.Str("name"), Type = "group" };
                boards.Add(group);
                var ids = category.Arr("forums");
                if (ids == null) continue;
                foreach (var id in ids)
                    parents[id.ValueType == JsonValueType.String ? id.GetString() : id.Stringify()] = group.Fid;
            }
            var seen = new HashSet<string>(boards.Select(board => board.Fid));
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
                    ParentFid = o.Str("fup", parents.ContainsKey(fid) ? parents[fid] : ""),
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
                if (b.IsGroup) continue;
                var depth = 0;
                var p = b.ParentFid;
                string categoryName = null;
                while (!string.IsNullOrEmpty(p) && byId.ContainsKey(p) && depth < 4)
                {
                    var parent = byId[p];
                    if (string.IsNullOrEmpty(categoryName))
                    {
                        categoryName = parent.Name;
                    }
                    if (parent.IsGroup)
                    {
                        break;
                    }
                    depth++;
                    p = parent.ParentFid;
                }
                b.Depth = depth;
                b.CategoryName = categoryName;
            }
            return boards;
        }

        private static void CollectForums(JsonArray arr, List<JsonObject> into)
        {
            foreach (var o in arr.Items())
            {
                into.Add(o);
                // 部分版本把子板块嵌在 forumlist 字段里
                CollectForums(o.Arr("forumlist"), into);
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

            result.Threads = ParseTopics(vars.Arr("forum_threadlist"));
            if (vars.Arr("forum_threadlist") == null && root.Obj("Message") != null)
                throw new DiscuzApiException(root.Obj("Message").Str("messagestr", Strings.Get("InvalidResponse")));
            result.IsLastPage = result.Threads.Count < result.PerPage || result.ThreadsCount > 0 && page * result.PerPage >= result.ThreadsCount;
            return result;
        }

        private static List<ThreadItem> ParseTopics(JsonArray items)
        {
            return items.Items().Where(o => o.Str("tid").Length > 0).Select(o => new ThreadItem
            {
                Tid = o.Str("tid"), Subject = WebUtility.HtmlDecode(o.Str("subject")),
                Author = o.Str("author"), AuthorId = o.Str("authorid"),
                Replies = o.Int("replies"), Views = o.Int("views"),
                Dateline = o.Str("dbdateline", o.Str("dateline")).FromUnix(),
                LastPost = o.Str("dblastpost", o.Str("lastpost")).FromUnix(),
                IsTop = o.Int("displayorder") > 0, IsDigest = o.Int("digest") > 0
            }).ToList();
        }

        public async Task<List<ThreadItem>> GetLatestAsync()
        {
            var boards = await GetForumIndexAsync();
            var fids = string.Join(",", boards.Where(b => !b.IsGroup).Select(b => b.Fid));
            if (fids.Length == 0) return new List<ThreadItem>();
            var root = await FetchAsync("newthreads", "start=0&limit=20&fids=" + Uri.EscapeDataString(fids));
            var items = root.Obj("Variables").Arr("data");
            if (items == null) throw new DiscuzApiException(root.Obj("Message").Str("messagestr", Strings.Get("InvalidResponse")));
            return ParseTopics(items);
        }

        public async Task<List<ThreadItem>> SearchAsync(string query)
        {
            if (string.IsNullOrEmpty(FormHash)) await GetForumIndexAsync();
            var fields = new Dictionary<string,string> { { "formhash", FormHash ?? "" },
                { "searchsubmit", "yes" }, { "srchtype", "title" }, { "srchtxt", query } };
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(TimeoutSeconds)))
            using (var form = new HttpFormUrlEncodedContent(fields))
            using (var response = await Client.PostAsync(new Uri(_base + "/search.php?mod=forum&mobile=no"), form).AsTask(timeout.Token))
            {
                response.EnsureSuccessStatusCode();
                var doc = new HtmlDocument();
                doc.LoadHtml(await response.Content.ReadAsStringAsync().AsTask(timeout.Token));
                var results = doc.GetElementbyId("threadlist");
                if (results == null)
                {
                    if (doc.DocumentNode.Descendants("p").Any(p => p.GetAttributeValue("class", "").Split(' ').Contains("emp")))
                        return new List<ThreadItem>();
                    var reason = doc.GetElementbyId("messagetext");
                    throw new DiscuzApiException(reason == null ? Strings.Get("SearchUnavailable") : WebUtility.HtmlDecode(reason.InnerText).Trim());
                }
                var list = new List<ThreadItem>();
                foreach (var link in results.Descendants("a"))
                {
                    var href = WebUtility.HtmlDecode(link.GetAttributeValue("href", ""));
                    var match = Regex.Match(href, @"(?:[?&]tid=|thread-)(\d+)");
                    if (match.Success && !list.Any(t => t.Tid == match.Groups[1].Value))
                        list.Add(new ThreadItem { Tid = match.Groups[1].Value, Subject = WebUtility.HtmlDecode(link.InnerText).Trim() });
                }
                return list;
            }
        }

        /// <summary>帖子详情（thread）。</summary>
        public async Task<ThreadDetail> GetThreadAsync(string tid, int page, int perPage = 0)
        {
            var q = "tid=" + Uri.EscapeDataString(tid) + "&page=" + page.ToString(CultureInfo.InvariantCulture);
            if (perPage > 0)
            {
                q += "&ppp=" + perPage.ToString(CultureInfo.InvariantCulture);
            }
            var root = await FetchAsync("viewthread", q);
            var vars = root.Obj("Variables");

            var th = vars.Obj("thread");
            if (th == null || vars.Arr("postlist").Items().Count == 0 && root.Obj("Message") != null) throw new DiscuzApiException(root.Obj("Message").Str("messagestr", Strings.Get("InvalidResponse")));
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
                    Time = o.Str("dbdateline", o.Str("dateline")).FromUnix(),
                    Floor = o.Int("number", floorBase + i + 1),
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
            var succeed = val == "login_succeed" || (string.IsNullOrEmpty(val) && !string.IsNullOrEmpty(MemberUid) && MemberUid != "0");

            var result = new LoginResult
            {
                Succeed = succeed,
                Message = msg.Str("messagestr", succeed ? "登录成功" : "登录失败")
            };
            if (succeed)
            {
                result.Profile = await GetProfileAsync();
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

            ClearLocalSession();
            return message;
        }

        internal void ClearLocalSession()
        {
            // 清空该站点全部 Cookie（domain 可能是 .host 或 host）
            foreach (var cookieUri in new[] { new Uri(_base + "/"), ApiUri("logout", null) })
            {
                try
                {
                    var cookies = _filter.CookieManager.GetCookies(cookieUri);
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
            SiteStateStore.Clear(ForumStore.KeyFor(_base));
            MemberUid = "0";
            MemberName = "";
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
            var root = await FetchAsync("sendreply", "replysubmit=yes&tid=" + Uri.EscapeDataString(tid), true, form);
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
            var root = await FetchAsync("newthread", "topicsubmit=yes&fid=" + Uri.EscapeDataString(fid), true, form);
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
                if (_direct != null) _direct.Dispose();
                _http.Dispose();
                _filter.Dispose();
            }
            catch
            {
            }
        }
    }
}
