using System.Threading.Tasks;
using DiscuzAssistant.Models;

namespace DiscuzAssistant.Services
{
    public interface IDiscuzApi : IForumProvider
    {
        Task<LoginResult> LoginAsync(string username, string password, string questionId, string answer);
        Task<UserProfile> GetProfileAsync();
    }
}
