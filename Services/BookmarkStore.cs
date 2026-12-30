using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage;
using NorikaeMetro.Models;

namespace NorikaeMetro.Services
{
    public static class BookmarkStore
    {
        private const string FileName = "saved_searches.json";

        public static async Task<List<SavedSearch>> LoadAsync()
        {
            var list = new List<SavedSearch>();
            try
            {
                var item = await ApplicationData.Current.LocalFolder.TryGetItemAsync(FileName);
                var file = item as StorageFile;
                if (file == null) return list;
                string text = await FileIO.ReadTextAsync(file);
                if (string.IsNullOrWhiteSpace(text)) return list;
                var arr = JsonArray.Parse(text);
                foreach (var v in arr)
                {
                    if (v.ValueType != JsonValueType.Object) continue;
                    var o = v.GetObject();
                    list.Add(new SavedSearch
                    {
                        Id = GetStr(o, "id") ?? Guid.NewGuid().ToString("N"),
                        From = GetStr(o, "from") ?? "",
                        To = GetStr(o, "to") ?? "",
                        Via = GetStr(o, "via") ?? "",
                        TimeType = (int)GetNum(o, "timeType", 1),
                        SortOrder = (int)GetNum(o, "sortOrder", 0),
                        TimestampTicks = (long)GetNum(o, "ticks", DateTimeOffset.Now.Ticks),
                        IsBookmark = o.ContainsKey("bookmark") && o["bookmark"].ValueType == JsonValueType.Boolean && o["bookmark"].GetBoolean()
                    });
                }
            }
            catch { }
            return list
                .OrderByDescending(x => x.IsBookmark)
                .ThenByDescending(x => x.TimestampTicks)
                .ToList();
        }

        public static async Task SaveAsync(List<SavedSearch> items)
        {
            try
            {
                var arr = new JsonArray();
                foreach (var x in items.Take(60))
                {
                    var o = new JsonObject();
                    o["id"] = JsonValue.CreateStringValue(x.Id ?? Guid.NewGuid().ToString("N"));
                    o["from"] = JsonValue.CreateStringValue(x.From ?? "");
                    o["to"] = JsonValue.CreateStringValue(x.To ?? "");
                    o["via"] = JsonValue.CreateStringValue(x.Via ?? "");
                    o["timeType"] = JsonValue.CreateNumberValue(x.TimeType);
                    o["sortOrder"] = JsonValue.CreateNumberValue(x.SortOrder);
                    o["ticks"] = JsonValue.CreateNumberValue(x.TimestampTicks);
                    o["bookmark"] = JsonValue.CreateBooleanValue(x.IsBookmark);
                    arr.Add(o);
                }
                var file = await ApplicationData.Current.LocalFolder.CreateFileAsync(FileName, CreationCollisionOption.ReplaceExisting);
                await FileIO.WriteTextAsync(file, arr.Stringify());
            }
            catch { }
        }

        public static async Task AddHistoryAsync(RouteSearchQuery q)
        {
            if (q == null || string.IsNullOrWhiteSpace(q.From) || string.IsNullOrWhiteSpace(q.To)) return;
            var items = await LoadAsync();
            var existing = items.FirstOrDefault(x =>
                x.From == q.From.Trim() && x.To == q.To.Trim() && (x.Via ?? "") == (q.Via ?? "").Trim());
            bool keepStar = existing != null && existing.IsBookmark;
            if (existing != null) items.Remove(existing);
            items.Insert(0, new SavedSearch
            {
                From = q.From.Trim(),
                To = q.To.Trim(),
                Via = (q.Via ?? "").Trim(),
                TimeType = q.TimeType,
                SortOrder = q.SortOrder,
                TimestampTicks = q.DateTime.Ticks,
                IsBookmark = keepStar
            });
            await SaveAsync(items);
        }

        private static string GetStr(JsonObject o, string key)
        {
            return (o.ContainsKey(key) && o[key].ValueType == JsonValueType.String) ? o[key].GetString() : null;
        }

        private static double GetNum(JsonObject o, string key, double def)
        {
            return (o.ContainsKey(key) && o[key].ValueType == JsonValueType.Number) ? o[key].GetNumber() : def;
        }
    }
}
