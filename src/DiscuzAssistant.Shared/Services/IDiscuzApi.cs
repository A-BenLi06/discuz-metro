using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DiscuzAssistant.Models;
using Windows.Data.Json;

namespace DiscuzAssistant.Services
{
    /// <summary>
    /// Discuz! 接口服务契约（共享视图模型依赖此接口，便于用模拟数据测试）。
    /// </summary>
    public interface IDiscuzApi : IDisposable
    {
        string BaseUrl { get; }

        string Host { get; }

        string FormHash { get; }

        string MemberUid { get; }

        string MemberName { get; }

        bool UsingDirectMode { get; }

        Task<List<Board>> GetForumIndexAsync();

        Task<BoardThreads> GetThreadsAsync(string fid, int page, int perPage);

        Task<ThreadDetail> GetThreadAsync(string tid, int page, int perPage);

        Task<LoginResult> LoginAsync(string username, string password, string questionId, string answer);

        Task<UserProfile> GetProfileAsync();

        Task<string> LogoutAsync();

        Task<int> CheckNewPmAsync();

        Task<string> SendReplyAsync(string tid, string message);

        Task<string> SendThreadAsync(string fid, string subject, string message);

        Task<JsonObject> FetchAsync(
            string module,
            string query,
            bool post = false,
            IEnumerable<KeyValuePair<string, string>> form = null);
    }
}
