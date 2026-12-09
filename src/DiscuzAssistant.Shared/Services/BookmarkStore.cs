using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DiscuzAssistant.Helpers;
using DiscuzAssistant.Models;
using Windows.Data.Json;
using Windows.Storage;

namespace DiscuzAssistant.Services
{
    internal static class BookmarkStore
    {
        private const string FileName = "bookmarks.json";
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

        private static async Task<JsonArray> ReadAsync()
        {
            try
            {
                var file = await AppData.Folder.GetFileAsync(FileName);
                return JsonArray.Parse(await FileIO.ReadTextAsync(file));
            }
            catch (FileNotFoundException) { return new JsonArray(); }
        }

        public static async Task<List<ThreadItem>> ListAsync()
        {
            await Gate.WaitAsync();
            try
            {
                return (await ReadAsync()).Items().Select(o => new ThreadItem {
                    Host = o.Str("site"), Tid = o.Str("tid"), Subject = o.Str("subject") }).ToList();
            }
            finally { Gate.Release(); }
        }

        public static Task<bool> ToggleAsync(string site, string tid, string subject)
        {
            return UpdateAsync(site, tid, subject);
        }

        public static Task RemoveSiteAsync(string site) { return UpdateAsync(site, null, null); }

        private static async Task<bool> UpdateAsync(string site, string tid, string subject)
        {
            await Gate.WaitAsync();
            try
            {
                var entries = await ReadAsync();
                bool found = false;
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    var entry = entries[i].GetObject();
                    if (entry.Str("site") == site && (tid == null || entry.Str("tid") == tid))
                    {
                        entries.RemoveAt(i);
                        found = true;
                    }
                }
                if (tid == null && !found) return false;
                if (tid != null && !found)
                {
                    var entry = new JsonObject();
                    entry["site"] = JsonValue.CreateStringValue(site);
                    entry["tid"] = JsonValue.CreateStringValue(tid);
                    entry["subject"] = JsonValue.CreateStringValue(subject ?? "");
                    entries.Insert(0, entry);
                }
                await AppData.ReplaceTextAsync(FileName, entries.Stringify());
                return !found;
            }
            finally { Gate.Release(); }
        }
    }
}
