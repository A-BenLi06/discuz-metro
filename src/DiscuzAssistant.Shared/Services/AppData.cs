using System;
using System.Threading.Tasks;
using Windows.Storage;

namespace DiscuzAssistant.Services
{
    /// <summary>
    /// 应用本地数据读写封装（ApplicationData）。
    /// </summary>
    public static class AppData
    {
        public static ApplicationDataContainer Settings
        {
            get { return ApplicationData.Current.LocalSettings; }
        }

        public static StorageFolder Folder
        {
            get { return ApplicationData.Current.LocalFolder; }
        }

        public static async Task ReplaceTextAsync(string name, string content)
        {
            var temp = await Folder.CreateFileAsync(name + ".tmp", CreationCollisionOption.GenerateUniqueName);
            await FileIO.WriteTextAsync(temp, content);
            await temp.RenameAsync(name, NameCollisionOption.ReplaceExisting);
        }

        public static async Task<bool> WriteTextAsync(string fileName, string content)
        {
            try
            {
                var file = await Folder.CreateFileAsync(fileName, CreationCollisionOption.ReplaceExisting);
                await FileIO.WriteTextAsync(file, content);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static async Task<string> ReadTextAsync(string fileName)
        {
            try
            {
                var file = await Folder.GetFileAsync(fileName);
                return await FileIO.ReadTextAsync(file);
            }
            catch
            {
                return null;
            }
        }

        public static async Task<bool> DeleteFileAsync(string fileName)
        {
            try
            {
                var file = await Folder.GetFileAsync(fileName);
                await file.DeleteAsync();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
