using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HelmetDesk.Core.Search
{
    /// <summary>
    /// Text matching of the global search (sidebar, Ctrl+K): case and accents don't matter ("acai" finds "Açaí"),
    /// and every typed word must appear somewhere in the item. Words found in the title score higher.
    /// </summary>
    public static class SearchText
    {
        /// <summary>Lower case without accents: "Açaí Ñ" → "acai n".</summary>
        public static string Fold(string? s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var d = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (var ch in d)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(ch));
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>The typed words, folded. Empty when the query is blank.</summary>
        public static string[] Words(string? query) =>
            Fold(query).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        /// <summary>
        /// -1 when some word is missing; otherwise a score: +1 per word in the title, +3 more when the title starts with the
        /// first word, +5 when the title is the whole query.
        /// </summary>
        public static int Score(string[] words, string? title, params string?[] others)
        {
            if (words.Length == 0) return -1;
            var t = Fold(title);
            var all = t + "\n" + string.Join("\n", others.Select(Fold));
            int score = 0;
            foreach (var w in words)
            {
                if (!all.Contains(w, StringComparison.Ordinal)) return -1;
                if (t.Contains(w, StringComparison.Ordinal)) score++;
            }
            if (t.StartsWith(words[0], StringComparison.Ordinal)) score += 3;
            if (t == string.Join(" ", words)) score += 5;
            return score;
        }
    }
}
