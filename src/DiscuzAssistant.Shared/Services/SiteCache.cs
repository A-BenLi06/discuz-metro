using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using DiscuzAssistant.Models;

namespace DiscuzAssistant.Services
{
    public static class SiteCache
    {
        private static string FileName(string key) { return "boards_v2_" + key + ".json"; }

        public static async Task SaveAsync(string key, List<Board> boards)
        {
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(List<Board>)).WriteObject(stream, boards);
                await AppData.ReplaceTextAsync(FileName(key), Encoding.UTF8.GetString(stream.ToArray(), 0, (int)stream.Length));
            }
        }

        public static async Task<List<Board>> LoadAsync(string key)
        {
            var raw = await AppData.ReadTextAsync(FileName(key));
            if (raw == null) return null;
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(raw)))
                    return (List<Board>)new DataContractJsonSerializer(typeof(List<Board>)).ReadObject(stream);
            }
            catch (System.Runtime.Serialization.SerializationException) { return null; }
        }

        public static async Task<bool> IsFreshAsync(string key)
        {
            try
            {
                var file = await AppData.Folder.GetFileAsync(FileName(key));
                return DateTimeOffset.UtcNow - file.DateCreated < TimeSpan.FromMinutes(30);
            }
            catch (FileNotFoundException) { return false; }
        }

        public static async Task ClearAsync(string key)
        {
            await AppData.DeleteFileAsync(FileName(key));
            await AppData.DeleteFileAsync("boards_" + key + ".json");
        }
    }
}
