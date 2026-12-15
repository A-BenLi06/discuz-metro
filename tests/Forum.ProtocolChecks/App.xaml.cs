using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using DiscuzAssistant.Services;
using Windows.ApplicationModel.Activation;
using Windows.Data.Json;
using Windows.Foundation;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace Forum.ProtocolChecks
{
    sealed partial class App : Application
    {
        public App() { InitializeComponent(); }

        protected override async void OnLaunched(LaunchActivatedEventArgs args)
        {
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 24 };
            Window.Current.Content = status;
            Window.Current.Activate();
            var checks = new List<string>();
            try
            {
                await CheckDiscourseAsync();
                checks.Add("PASS Discourse authorization, identity, write requests, post stream and logout");
                await CheckDiscuzAsync();
                checks.Add("PASS Discuz login, search, reply and new topic");
                await CheckBookmarksAsync();
                checks.Add("PASS local bookmarks isolated by installation path");
                await CheckIconsAsync();
                checks.Add("PASS board, sub-board, site icon parsing, cache roundtrip and ICO transcoding");
            }
            catch (Exception ex) { checks.Add("FAIL " + ex); }
            status.Text = string.Join("\n", checks);
            await AppData.ReplaceTextAsync("result.txt", status.Text);
        }

        private static void Expect(bool valid, string field)
        {
            if (!valid) throw new InvalidOperationException(field);
        }

        private const string Site = "https://forums.example.invalid/community";
        private const string TestKey = "test-account-key";

        private static string EncryptResponse(DiscourseAuthorization flow, bool validNonce)
        {
            var query = new WwwFormUrlDecoder(flow.RequestUri.Query.Substring(1));
            var pem = query.GetFirstValueByName("public_key").Split('\n');
            var blob = CryptographicBuffer.DecodeFromBase64String(string.Concat(pem.Skip(1).Take(pem.Length - 2)));
            var rsa = AsymmetricKeyAlgorithmProvider.OpenAlgorithm(AsymmetricAlgorithmNames.RsaPkcs1);
            var key = rsa.ImportPublicKey(blob, CryptographicPublicKeyBlobType.X509SubjectPublicKeyInfo);
            var reply = new JsonObject();
            reply["nonce"] = JsonValue.CreateStringValue(validNonce ? query.GetFirstValueByName("nonce") : "another-request");
            reply["key"] = JsonValue.CreateStringValue(TestKey);
            var data = CryptographicBuffer.ConvertStringToBinary(reply.Stringify(), BinaryStringEncoding.Utf8);
            return CryptographicBuffer.EncodeToBase64String(CryptographicEngine.Encrypt(key, data, null));
        }

        private static async Task CheckDiscourseAsync()
        {
            var flow = new DiscourseAuthorization(Site);
            bool rejected = false;
            try { flow.ReadResponse(EncryptResponse(flow, false)); }
            catch (InvalidOperationException) { rejected = true; }
            Expect(rejected, "nonce validation");
            var key = flow.ReadResponse(EncryptResponse(flow, true));
            int writes = 0;
            var filter = new FixtureFilter((req, form) =>
            {
                Expect(req.Headers["User-Api-Key"] == TestKey, "account authorization");
                switch (req.RequestUri.AbsolutePath)
                {
                    case "/community/session/current.json": return "{\"current_user\":{\"id\":7,\"username\":\"reader\"}}";
                    case "/community/posts.json":
                        writes++;
                        Expect(req.Method == HttpMethod.Post && form.GetFirstValueByName("raw") == "a & b", "encoded post body");
                        if (writes == 1) Expect(form.GetFirstValueByName("topic_id") == "17", "reply target");
                        else Expect(form.GetFirstValueByName("category") == "3" && form.GetFirstValueByName("title") == "title", "topic category");
                        return "{\"id\":88}";
                    case "/community/t/17.json":
                        return "{\"title\":\"Topic\",\"post_stream\":{\"stream\":[11,42,77],\"posts\":[{\"id\":11,\"post_number\":1}]}}";
                    case "/community/t/17/posts.json":
                        Expect(new WwwFormUrlDecoder(req.RequestUri.Query.Substring(1)).GetFirstValueByName("post_ids[]") == "77", "post stream ID");
                        return "{\"post_stream\":{\"posts\":[{\"id\":77,\"post_number\":9,\"cooked\":\"<p>Third</p>\"}]}}";
                    default: throw new InvalidOperationException(req.RequestUri.AbsolutePath);
                }
            });
            using (var api = new DiscourseApi(Site, filter))
            {
                api.ForgetKey();
                Expect((await api.LoginAsync(key)).Uid == "7", "verified profile");
                using (var restored = new DiscourseApi(Site)) Expect(restored.HasKey, "secure session restore");
                Expect(await api.SendReplyAsync("17", "a & b") == null, "reply response");
                Expect(await api.SendThreadAsync("3", "title", "a & b") == null && writes == 2, "no repeated writes");
                var page = await api.GetThreadAsync("17", 2, 2);
                Expect(page.PageCount == 2 && page.Posts.Single().Floor == 9, "non-contiguous floors");
                await api.LogoutAsync();
                using (var restored = new DiscourseApi(Site)) Expect(!restored.HasKey, "logout persisted");
            }
        }

        private static async Task CheckDiscuzAsync()
        {
            int writes = 0;
            var filter = new FixtureFilter((req, form) =>
            {
                if (req.RequestUri.AbsolutePath.EndsWith("/search.php"))
                {
                    Expect(form.GetFirstValueByName("srchtxt") == "a & b" && form.GetFirstValueByName("formhash") == "hash", "search");
                    return "<div id='threadlist'><h3><a href='forum.php?mod=viewthread&amp;tid=17'>Result</a></h3></div>";
                }
                var query = new WwwFormUrlDecoder(req.RequestUri.Query.Substring(1));
                const string variables = "\"Variables\":{\"formhash\":\"hash\",\"member_uid\":\"7\",\"member_username\":\"reader\"}";
                string message;
                switch (query.GetFirstValueByName("module"))
                {
                    case "login":
                        Expect(form.GetFirstValueByName("username") == "reader" && form.GetFirstValueByName("password") == "example", "login fields");
                        message = "login_succeed"; break;
                    case "profile": return "{" + variables + "}";
                    case "sendreply":
                        writes++;
                        Expect(query.GetFirstValueByName("replysubmit") == "yes" && form.GetFirstValueByName("tid") == "17", "reply");
                        message = "post_reply_succeed"; break;
                    case "newthread":
                        writes++;
                        Expect(query.GetFirstValueByName("topicsubmit") == "yes" && form.GetFirstValueByName("fid") == "3", "new topic");
                        message = "post_newthread_succeed"; break;
                    default: throw new InvalidOperationException(req.RequestUri.Query);
                }
                return "{" + variables + ",\"Message\":{\"messageval\":\"" + message + "\"}}";
            });
            using (var api = new DiscuzApi(Site, filter))
            {
                Expect((await api.LoginAsync("reader", "example", "0", "")).Profile.Uid == "7", "login");
                Expect((await api.SearchAsync("a & b")).Single().Tid == "17", "search result");
                Expect(await api.SendReplyAsync("17", "reply") == null, "reply response");
                Expect(await api.SendThreadAsync("3", "title", "body") == null && writes == 2, "topic response");
            }
        }

        private static async Task CheckBookmarksAsync()
        {
            await BookmarkStore.RemoveSiteAsync(Site);
            await BookmarkStore.RemoveSiteAsync(Site + "/other");
            await BookmarkStore.ToggleAsync(Site, "17", "one");
            await BookmarkStore.ToggleAsync(Site + "/other", "17", "two");
            await BookmarkStore.RemoveSiteAsync(Site);
            var entry = (await BookmarkStore.ListAsync()).Single();
            Expect(entry.Host == Site + "/other" && entry.Subject == "two", "site-qualified bookmark");
            Expect(!await BookmarkStore.ToggleAsync(entry.Host, entry.Tid, entry.Subject), "remove bookmark");
        }

        private static async Task CheckIconsAsync()
        {
            var baseUri = new Uri(Site + "/");
            var dzVars = JsonObject.Parse("{" +
                "\"catlist\":[{\"fid\":\"1\",\"name\":\"Cat\",\"forums\":[\"10\"]}]," +
                "\"forumlist\":[{" +
                    "\"fid\":\"10\",\"name\":\"Main &amp; Tech\",\"type\":\"forum\",\"threads\":\"5\",\"posts\":\"8\",\"todayposts\":\"1\"," +
                    "\"icon\":\"https://forums.example.invalid/community/data/attachment/common/../../../template/metro/icon10.png\"," +
                    "\"sublist\":[{\"fid\":\"11\",\"name\":\"Sub Html\",\"icon\":\"<img src=\\\"6d/common_11_icon.png\\\" />\",\"threads\":\"2\",\"posts\":\"3\",\"todayposts\":\"1\"}]" +
                "},{" +
                    "\"fid\":\"12\",\"name\":\"Svg Skip\",\"type\":\"forum\",\"icon\":\"/assets/logo.svg\"" +
                "}]}");
            var dzBoards = DiscuzApi.ParseForumIndex(dzVars, baseUri);
            var b10 = dzBoards.Single(b => b.Fid == "10");
            var b11 = dzBoards.Single(b => b.Fid == "11");
            var b12 = dzBoards.Single(b => b.Fid == "12");
            Expect(b10.Name == "Main & Tech", "discuz html decode");
            Expect(b10.IconUrl == "https://forums.example.invalid/community/template/metro/icon10.png", "discuz .. path normalization");
            Expect(b11.Depth == 1 && b11.ParentFid == "10", "discuz nested sublist parent");
            Expect(b11.IconUrl == "https://forums.example.invalid/community/data/attachment/common/6d/common_11_icon.png", "discuz img html & bare icon normalization");
            Expect(b12.IconUrl == null, "discuz skip unsupported svg");

            var dzFilter = new FixtureFilter((req, form) =>
            {
                var q = new WwwFormUrlDecoder(req.RequestUri.Query.Substring(1));
                if (q.GetFirstValueByName("module") == "forumdisplay")
                {
                    return "{\"Variables\":{\"formhash\":\"hash\",\"tpp\":\"20\"," +
                        "\"forum\":{\"name\":\"Main\",\"threads\":\"5\",\"icon\":\"common/common_10_icon.png\"}," +
                        "\"sublist\":[{\"fid\":\"11\",\"name\":\"SubOne\",\"icon\":\"/custom/sub11.png\",\"threads\":\"2\",\"posts\":\"9\",\"todayposts\":\"1\"}]," +
                        "\"forum_threadlist\":[]}}";
                }
                throw new InvalidOperationException(req.RequestUri.Query);
            });
            using (var dz = new DiscuzApi(Site, dzFilter))
            {
                var dt = await dz.GetThreadsAsync("10", 1, 20);
                Expect(dt.ForumIconUrl == "https://forums.example.invalid/community/data/attachment/common/common_10_icon.png", "discuz forumdisplay icon");
                Expect(dt.SubBoards.Count == 1 && dt.SubBoards[0].IconUrl == "https://forums.example.invalid/custom/sub11.png", "discuz forumdisplay sublist icon");
            }

            var dcFilter = new FixtureFilter((req, form) =>
            {
                if (req.RequestUri.AbsolutePath == "/community/categories.json")
                {
                    return "{\"category_list\":{\"categories\":[{" +
                        "\"id\":3,\"name\":\"Announcements\",\"slug\":\"ann\",\"color\":\"00AEEF\",\"topic_count\":10,\"post_count\":20," +
                        "\"uploaded_logo\":{\"url\":\"/uploads/light.png\"}," +
                        "\"uploaded_logo_dark\":{\"url\":\"/uploads/dark.png\"}," +
                        "\"subcategory_list\":[{\"id\":4,\"parent_category_id\":3,\"name\":\"SubCat\",\"slug\":\"subcat\",\"color\":\"12A89D\",\"topic_count\":2,\"post_count\":4,\"uploaded_logo\":{\"url\":\"/uploads/sub.png\"}}]" +
                        "}]}}";
                }
                if (req.RequestUri.AbsolutePath == "/community/c/ann/3/l/latest.json")
                {
                    return "{\"topic_list\":{\"per_page\":30,\"topics\":[]}}";
                }
                throw new InvalidOperationException(req.RequestUri.AbsolutePath);
            });
            using (var dc = new DiscourseApi(Site, dcFilter))
            {
                dc.ForgetKey();
                var dcBoards = await dc.GetForumIndexAsync();
                var c3 = dcBoards.Single(b => b.Fid == "3");
                var c4 = dcBoards.Single(b => b.Fid == "4");
                Expect(c3.IconUrl == "https://forums.example.invalid/uploads/dark.png" && c3.IconIsDarkReady && c3.ColorHex == "#00AEEF", "discourse dark logo & color");
                Expect(c4.IconUrl == "https://forums.example.invalid/uploads/sub.png" && !c4.IconIsDarkReady && c4.Depth == 1, "discourse subcategory logo");
                var dcThreads = await dc.GetThreadsAsync("3", 1, 20);
                Expect(dcThreads.ForumIconUrl == c3.IconUrl && dcThreads.SubBoards.Count == 1 && dcThreads.SubBoards[0].Fid == "4", "discourse sub-boards in GetThreadsAsync");
            }

            var htmlCandidates = SiteIconResolver.ExtractHtmlIconCandidates(
                "<head><link rel='mask-icon' href='/pin.svg'><link rel='icon' sizes='32x32' href='/f32.png'><link rel='apple-touch-icon' sizes='180x180' href='/apple.png'></head>",
                baseUri);
            Expect(htmlCandidates.Count == 2 && htmlCandidates[0] == "https://forums.example.invalid/apple.png", "html icon preference & svg filter");

            const string testKey = "__icon_roundtrip_test__";
            await SiteCache.ClearAsync(testKey);
            await SiteCache.SaveAsync(testKey, dzBoards);
            var reloaded = await SiteCache.LoadAsync(testKey);
            await SiteCache.ClearAsync(testKey);
            Expect(reloaded != null && reloaded.Single(b => b.Fid == "11").IconUrl == b11.IconUrl, "SiteCache icon roundtrip");

            var sampleIco = new byte[]
            {
                0x00, 0x00, 0x01, 0x00, 0x01, 0x00,
                0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x20, 0x00, 0x30, 0x00, 0x00, 0x00, 0x16, 0x00, 0x00, 0x00,
                0x28, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00, 0x01, 0x00, 0x20, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0xC6, 0x72, 0x00, 0xFF, 0x00, 0x00, 0x00, 0x00
            };
            var normalizedIco = await IconCache.NormalizeImagePayloadAsync(sampleIco);
            Expect(normalizedIco != null && normalizedIco.Extension == ".png" &&
                   normalizedIco.Bytes.Length > 8 && normalizedIco.Bytes[0] == 0x89 && normalizedIco.Bytes[1] == 0x50,
                "ICO to PNG transcoding");
        }
    }

    internal sealed class FixtureFilter : IHttpFilter
    {
        private readonly Func<HttpRequestMessage, WwwFormUrlDecoder, string> _respond;
        internal FixtureFilter(Func<HttpRequestMessage, WwwFormUrlDecoder, string> respond) { _respond = respond; }

        public IAsyncOperationWithProgress<HttpResponseMessage,HttpProgress> SendRequestAsync(HttpRequestMessage request)
        {
            return AsyncInfo.Run<HttpResponseMessage,HttpProgress>(async (token, progress) =>
            {
                var form = request.Content == null ? null : new WwwFormUrlDecoder(await request.Content.ReadAsStringAsync());
                return new HttpResponseMessage(HttpStatusCode.Ok) { Content = new HttpStringContent(_respond(request, form)) };
            });
        }
        public void Dispose() { }
    }
}
