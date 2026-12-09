using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DiscuzAssistant.Models;

namespace DiscuzAssistant.Services
{
    public interface IForumProvider : IDisposable
    {
        string MemberUid { get; }
        string MemberName { get; }
        Task<List<Board>> GetForumIndexAsync();
        Task<BoardThreads> GetThreadsAsync(string fid, int page, int perPage);
        Task<ThreadDetail> GetThreadAsync(string tid, int page, int perPage);
        Task<List<ThreadItem>> GetLatestAsync();
        Task<List<ThreadItem>> SearchAsync(string query);
        Task<string> SendReplyAsync(string tid, string message);
        Task<string> SendThreadAsync(string fid, string subject, string message);
        Task<string> LogoutAsync();
    }
}
