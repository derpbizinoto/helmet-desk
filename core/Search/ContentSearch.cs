using System.Collections.Generic;
using System.Linq;
using HelmetDesk.Core.Content;

namespace HelmetDesk.Core.Search
{
    /// <summary>Global search over the Conteúdo items: title, notes and channel name.</summary>
    public static class ContentSearch
    {
        /// <summary>Every matching content item, best first, then the most recently changed.</summary>
        public static List<ContentItem> Find(ContentData data, string? query)
        {
            var words = SearchText.Words(query);
            if (words.Length == 0) return new List<ContentItem>();
            var channels = data.Channels.ToDictionary(c => c.Id, c => c.Name);
            return data.Items
                .Select(i => (i, score: SearchText.Score(words, i.Title, i.Notes, channels.TryGetValue(i.ChannelId, out var n) ? n : "")))
                .Where(x => x.score >= 0)
                .OrderByDescending(x => x.score)
                .ThenByDescending(x => x.i.UpdatedAt)
                .Select(x => x.i)
                .ToList();
        }
    }
}
