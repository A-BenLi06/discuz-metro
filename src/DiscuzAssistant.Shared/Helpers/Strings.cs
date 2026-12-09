using Windows.ApplicationModel.Resources;

namespace DiscuzAssistant.Helpers
{
    internal static class Strings
    {
        public static string Get(string key)
        {
            return ResourceLoader.GetForCurrentView().GetString(key);
        }
    }
}
