namespace DiscuzAssistant.Models
{
    /// <summary>
    /// 登录结果。
    /// </summary>
    public class LoginResult
    {
        public bool Succeed { get; set; }

        public string Message { get; set; }

        public UserProfile Profile { get; set; }
    }
}
