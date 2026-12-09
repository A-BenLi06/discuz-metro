using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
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
