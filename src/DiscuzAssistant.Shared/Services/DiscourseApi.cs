using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using Windows.Data.Json;
using Windows.Security.Credentials;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace DiscuzAssistant.Services
{
    public sealed class DiscourseApi : IForumProvider
    {
        private readonly Uri _root;
        private readonly bool _customTransport;
        private int _certVersion;
        private HttpBaseProtocolFilter _filter;
        private HttpClient _http;
        private HttpBaseProtocolFilter _directFilter;
        private HttpClient _direct;
        private bool _preferDirect;
        private HttpClient Client { get { return _preferDirect && _direct != null ? _direct : _http; } }
        private readonly string _resource;
        private readonly Dictionary<string, string> _categories = new Dictionary<string, string>();
        private readonly Dictionary<string, Board> _boardMeta = new Dictionary<string, Board>();
        private readonly Dictionary<string, List<Board>> _subBoards = new Dictionary<string, List<Board>>();
        private string _key;
        public string MemberUid { get; private set; }
        public string MemberName { get; private set; }

        public DiscourseApi(string baseUrl) : this(baseUrl, null) { }

        internal DiscourseApi(string baseUrl, IHttpFilter transport)
        {
            _root = new Uri(baseUrl.TrimEnd('/') + "/");
            _resource = "Discourse/" + ForumStore.KeyFor(baseUrl);
            if (transport != null)
            {
                _customTransport = true;
                _http = HttpFactory.CreateClient(transport);
            }
            else
            {
                RebuildClients();
            }
            try
            {
                var credential = new PasswordVault().FindAllByResource(_resource).First();
                credential.RetrievePassword();
                _key = credential.Password;
                MemberName = credential.UserName;
            }
            catch (Exception ex) when ((uint)ex.HResult == 0x80070490) { }
        }

        private void RebuildClients()
        {
            _certVersion = ReadingPrefs.CertPolicyVersion;
            _filter = HttpFactory.CreateFilter(true, false);
            _http = HttpFactory.CreateClient(_filter);
            _directFilter = null;
            _direct = null;
        }

        private void EnsureClientsUpToDate()
        {
            if (_customTransport || _certVersion == ReadingPrefs.CertPolicyVersion)
            {
                return;
            }
            try
            {
                if (_direct != null) _direct.Dispose();
                if (_directFilter != null) _directFilter.Dispose();
                if (_http != null) _http.Dispose();
                if (_filter != null) _filter.Dispose();
            }
            catch
            {
            }
            RebuildClients();
        }

        private HttpClient GetAlternateClient(bool wasDirect)
        {
            if (wasDirect)
            {
                return _http;
            }
            if (_direct == null)
            {
                _directFilter = HttpFactory.CreateFilter(false, false);
                _direct = HttpFactory.CreateClient(_directFilter);
            }
            return _direct;
        }

        private async Task<JsonObject> RequestAsync(string path, Dictionary<string,string> form = null, string loginKey = null)
        {
            EnsureClientsUpToDate();
            var uri = new Uri(_root, path);
            if (!_root.IsBaseOf(uri)) throw new InvalidOperationException(Strings.Get("InvalidResponse"));
            bool usedDirect = _preferDirect && _direct != null;
            try
            {
                return await RequestOnceAsync(Client, uri, form, loginKey);
            }
            catch (Exception ex)
            {
                if (form == null && !_customTransport && !(ex is InvalidOperationException))
                {
                    try
                    {
                        var alt = GetAlternateClient(usedDirect);
                        var res = await RequestOnceAsync(alt, uri, null, loginKey);
                        _preferDirect = !usedDirect;
                        return res;
                    }
                    catch
                    {
                        throw HttpFactory.WrapNetworkError(ex, uri);
                    }
                }
                throw HttpFactory.WrapNetworkError(ex, uri);
            }
        }

        private async Task<JsonObject> RequestOnceAsync(HttpClient client, Uri uri, Dictionary<string, string> form, string loginKey)
        {
            using (var request = new HttpRequestMessage(form == null ? HttpMethod.Get : HttpMethod.Post, uri))
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            {
                var key = loginKey ?? _key;
                if (!string.IsNullOrEmpty(key))
                {
                    if (uri.Scheme != "https") throw new InvalidOperationException(Strings.Get("HttpsRequired"));
                    request.Headers.Append("User-Api-Key", key);
                }
                request.Headers.Accept.TryParseAdd("application/json");
                if (form != null) request.Content = new HttpFormUrlEncodedContent(form);
                using (var response = await client.SendRequestAsync(request).AsTask(timeout.Token))
                {
                    var raw = await response.Content.ReadAsStringAsync().AsTask(timeout.Token);
                    JsonObject root;
                    JsonObject.TryParse(raw, out root);
                    if (!response.IsSuccessStatusCode)
                    {
                        if ((int)response.StatusCode == 401 && loginKey == null) ForgetKey();
                        var errors = root.Arr("errors");
                        var message = errors == null ? "" : string.Join(" ", errors.Where(v => v.ValueType == JsonValueType.String).Select(v => v.GetString()));
                        throw new InvalidOperationException("HTTP " + (int)response.StatusCode + " " + message);
                    }
                    if (root == null) throw new InvalidOperationException(Strings.Get("InvalidResponse"));
                    return root;
                }
            }
        }

        public async Task<List<Board>> GetForumIndexAsync()
        {
            var root = await RequestAsync("categories.json?include_subcategories=true");
            var categories = root.Obj("category_list").Arr("categories");
            if (categories == null) throw new InvalidOperationException(Strings.Get("InvalidResponse"));
            _categories.Clear();
            _boardMeta.Clear();
            _subBoards.Clear();
            var boards = new List<Board>();
            var seen = new HashSet<string>();
            foreach (var item in categories.Items())
            {
                AddBoard(item, boards, seen, null);
                var parentName = WebUtility.HtmlDecode(item.Str("name"));
                foreach (var child in item.Arr("subcategory_list").Items()) AddBoard(child, boards, seen, parentName);
            }
            return boards;
        }

        private string ResolveMediaUrl(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }
            var trimmed = WebUtility.HtmlDecode(raw).Trim();
            if (trimmed.StartsWith("//"))
            {
                trimmed = _root.Scheme + ":" + trimmed;
            }
            Uri uri;
            if (!Uri.TryCreate(_root, trimmed, out uri))
            {
                return null;
            }
            if ((uri.Scheme != "http" && uri.Scheme != "https") || IconCache.IsUnsupportedExtension(uri.AbsolutePath))
            {
                return null;
            }
            return uri.AbsoluteUri;
        }

        private static string NormalizeHexColor(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }
            var hex = raw.Trim().TrimStart('#');
            if (hex.Length != 6)
            {
                return null;
            }
            for (int i = 0; i < 6; i++)
            {
                char c = hex[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                {
                    return null;
                }
            }
            return "#" + hex.ToUpperInvariant();
        }

        private void AddBoard(JsonObject item, List<Board> boards, HashSet<string> seen, string categoryName)
        {
            var id = item.Str("id");
            if (id.Length == 0 || !seen.Add(id)) return;
            _categories[id] = Uri.EscapeDataString(item.Str("slug")) + "/" + Uri.EscapeDataString(id);
            var parentId = item.Str("parent_category_id");
            var darkUrl = ResolveMediaUrl(item.Obj("uploaded_logo_dark").Str("url"));
            var lightUrl = ResolveMediaUrl(item.Obj("uploaded_logo").Str("url"));
            var board = new Board
            {
                Fid = id,
                ParentFid = parentId,
                CategoryName = categoryName,
                Name = WebUtility.HtmlDecode(item.Str("name")),
                Type = "forum",
                Threads = item.Int("topic_count"),
                Posts = item.Int("post_count"),
                Depth = parentId.Length == 0 ? 0 : 1,
                Description = WebUtility.HtmlDecode(item.Str("description_text")),
                IconUrl = darkUrl ?? lightUrl,
                IconIsDarkReady = !string.IsNullOrEmpty(darkUrl),
                ColorHex = NormalizeHexColor(item.Str("color"))
            };
            boards.Add(board);
            _boardMeta[id] = board;
            if (parentId.Length > 0)
            {
                List<Board> list;
                if (!_subBoards.TryGetValue(parentId, out list))
                {
                    list = new List<Board>();
                    _subBoards[parentId] = list;
                }
                list.Add(board);
            }
        }

        private static DateTime Date(string value)
        {
            DateTimeOffset parsed;
            return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)
                ? parsed.LocalDateTime : DateTime.MinValue;
        }

        private static List<ThreadItem> Topics(JsonArray array, JsonObject root)
        {
            if (array == null) throw new InvalidOperationException(Strings.Get("InvalidResponse"));
            var users = root.Arr("users").Items().ToLookup(u => u.Str("id"));
            return array.Items().Where(o => o.Str("id").Length > 0).Select(o =>
            {
                var poster = o.Arr("posters").Items().FirstOrDefault();
                var user = users[poster.Str("user_id")].FirstOrDefault();
                return new ThreadItem { Tid = o.Str("id"), Subject = WebUtility.HtmlDecode(o.Str("title")),
                    Author = user.Str("username"), Dateline = Date(o.Str("created_at")),
                    LastPost = Date(o.Str("last_posted_at")), Views = o.Int("views"),
                    Replies = Math.Max(0, o.Int("posts_count") - 1), IsTop = o.Bool("pinned") };
            }).ToList();
        }

        public async Task<BoardThreads> GetThreadsAsync(string fid, int page, int perPage)
        {
            if (!_categories.ContainsKey(fid)) await GetForumIndexAsync();
            var root = await RequestAsync("c/" + _categories[fid] + "/l/latest.json?page=" + (page - 1).ToString(CultureInfo.InvariantCulture));
            var list = root.Obj("topic_list");
            var result = new BoardThreads
            {
                Threads = Topics(list.Arr("topics"), root),
                PerPage = list.Int("per_page"),
                IsLastPage = string.IsNullOrEmpty(list.Str("more_topics_url"))
            };
            Board meta;
            if (_boardMeta.TryGetValue(fid, out meta))
            {
                result.ForumName = meta.Name;
                result.ForumIconUrl = meta.IconUrl;
                result.ForumIconIsDarkReady = meta.IconIsDarkReady;
                result.ForumColorHex = meta.ColorHex;
            }
            List<Board> subs;
            if (_subBoards.TryGetValue(fid, out subs) && subs.Count > 0)
            {
                result.SubBoards.AddRange(subs);
            }
            return result;
        }

        public async Task<List<ThreadItem>> GetLatestAsync()
        {
            var root = await RequestAsync("latest.json");
            return Topics(root.Obj("topic_list").Arr("topics"), root);
        }

        public async Task<List<ThreadItem>> SearchAsync(string query)
        {
            var root = await RequestAsync("search.json?q=" + Uri.EscapeDataString(query));
            return Topics(root.Arr("topics"), root);
        }

        public async Task<ThreadDetail> GetThreadAsync(string tid, int page, int perPage)
        {
            var path = "t/" + Uri.EscapeDataString(tid);
            var root = await RequestAsync(path + ".json");
            var stream = root.Obj("post_stream");
            var ids = stream.Arr("stream");
            if (ids == null) throw new InvalidOperationException(Strings.Get("InvalidResponse"));
            var size = perPage > 0 ? perPage : 20;
            var wanted = ids.Skip((page - 1) * size).Take(size).Select(v => v.Stringify()).ToList();
            var posts = stream.Arr("posts").Items().ToDictionary(o => o.Str("id"));
            var missing = wanted.Where(id => !posts.ContainsKey(id)).ToList();
            if (missing.Count > 0)
            {
                var batch = await RequestAsync(path + "/posts.json?" + string.Join("&", missing.Select(id => "post_ids%5B%5D=" + Uri.EscapeDataString(id))));
                foreach (var post in batch.Obj("post_stream").Arr("posts").Items()) posts[post.Str("id")] = post;
            }
            return new ThreadDetail { Tid = tid, Subject = WebUtility.HtmlDecode(root.Str("title")), Page = page,
                Views = root.Int("views"), Replies = Math.Max(0, ids.Count - 1), PerPage = size,
                PageCount = Math.Max(1, (ids.Count + size - 1) / size),
                Posts = wanted.Where(posts.ContainsKey).Select(id => posts[id]).Select(o => new PostItem {
                    Pid = o.Str("id"), Author = o.Str("username"), Floor = o.Int("post_number"),
                    IsOp = o.Int("post_number") == 1 || o.Str("user_id") == root.Obj("details").Obj("created_by").Str("id", "-"),
                    Html = o.Str("cooked"), Time = Date(o.Str("created_at")) }).ToList() };
        }

        public async Task<UserProfile> LoginAsync(string key)
        {
            var root = await RequestAsync("session/current.json", loginKey: key);
            var user = root.Obj("current_user");
            if (user.Str("id").Length == 0) throw new InvalidOperationException(Strings.Get("InvalidResponse"));
            var profile = new UserProfile { Uid = user.Str("id"), Username = user.Str("username") };
            var vault = new PasswordVault();
            vault.Add(new PasswordCredential(_resource, profile.Username, key));
            foreach (var old in vault.FindAllByResource(_resource).Where(c => c.UserName != profile.Username))
                vault.Remove(old);
            _key = key;
            MemberUid = profile.Uid;
            MemberName = profile.Username;
            return profile;
        }

        public bool HasKey { get { return !string.IsNullOrEmpty(_key); } }

        public void ForgetKey()
        {
            var vault = new PasswordVault();
            foreach (var entry in vault.RetrieveAll().Where(c => c.Resource == _resource)) vault.Remove(entry);
            _key = null;
            MemberUid = null;
            MemberName = null;
        }

        public Task<string> LogoutAsync()
        {
            ForgetKey();
            return Task.FromResult<string>(null);
        }

        private async Task<string> CreatePostAsync(Dictionary<string,string> fields)
        {
            var result = await RequestAsync("posts.json", fields);
            if (result.Str("id").Length == 0 && result.Str("action") != "enqueued")
                throw new InvalidOperationException(Strings.Get("InvalidResponse"));
            return null;
        }

        public Task<string> SendReplyAsync(string tid, string message)
        {
            return CreatePostAsync(new Dictionary<string,string> { { "topic_id", tid }, { "raw", message } });
        }

        public Task<string> SendThreadAsync(string fid, string subject, string message)
        {
            return CreatePostAsync(new Dictionary<string,string> { { "category", fid }, { "title", subject }, { "raw", message } });
        }

        public void Dispose()
        {
            try
            {
                if (_direct != null) _direct.Dispose();
                if (_directFilter != null) _directFilter.Dispose();
                if (_http != null) _http.Dispose();
                if (_filter != null) _filter.Dispose();
            }
            catch
            {
            }
        }
    }
}
