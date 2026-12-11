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
        private readonly HttpClient _http;
        private readonly string _resource;
        private readonly Dictionary<string, string> _categories = new Dictionary<string, string>();
        private string _key;
        public string MemberUid { get; private set; }
        public string MemberName { get; private set; }

        public DiscourseApi(string baseUrl) : this(baseUrl, null) { }

        internal DiscourseApi(string baseUrl, IHttpFilter transport)
        {
            _root = new Uri(baseUrl.TrimEnd('/') + "/");
            _resource = "Discourse/" + ForumStore.KeyFor(baseUrl);
            if (transport == null)
            {
                var filter = new HttpBaseProtocolFilter { AllowAutoRedirect = false };
                filter.CacheControl.ReadBehavior = HttpCacheReadBehavior.MostRecent;
                transport = filter;
            }
            _http = new HttpClient(transport);
            try
            {
                var credential = new PasswordVault().FindAllByResource(_resource).First();
                credential.RetrievePassword();
                _key = credential.Password;
                MemberName = credential.UserName;
            }
            catch (Exception ex) when ((uint)ex.HResult == 0x80070490) { }
        }

        private async Task<JsonObject> RequestAsync(string path, Dictionary<string,string> form = null, string loginKey = null)
        {
            var uri = new Uri(_root, path);
            if (!_root.IsBaseOf(uri)) throw new InvalidOperationException(Strings.Get("InvalidResponse"));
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
                using (var response = await _http.SendRequestAsync(request).AsTask(timeout.Token))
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
            var boards = new List<Board>();
            var seen = new HashSet<string>();
            foreach (var item in categories.Items())
            {
                AddBoard(item, boards, seen, null);
                var parentName = item.Str("name");
                foreach (var child in item.Arr("subcategory_list").Items()) AddBoard(child, boards, seen, parentName);
            }
            return boards;
        }

        private void AddBoard(JsonObject item, List<Board> boards, HashSet<string> seen, string categoryName)
        {
            var id = item.Str("id");
            if (id.Length == 0 || !seen.Add(id)) return;
            _categories[id] = Uri.EscapeDataString(item.Str("slug")) + "/" + Uri.EscapeDataString(id);
            boards.Add(new Board { Fid = id, ParentFid = item.Str("parent_category_id"), CategoryName = categoryName,
                Name = item.Str("name"), Type = "forum", Threads = item.Int("topic_count"), Posts = item.Int("post_count"),
                Depth = item.Str("parent_category_id").Length == 0 ? 0 : 1, Description = item.Str("description_text") });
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
            return new BoardThreads { Threads = Topics(list.Arr("topics"), root), PerPage = list.Int("per_page"),
                IsLastPage = string.IsNullOrEmpty(list.Str("more_topics_url")) };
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

        public void Dispose() { _http.Dispose(); }
    }
}
