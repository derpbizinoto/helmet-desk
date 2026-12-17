using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HelmetDesk.Core.Finance;

namespace HelmetDesk.Core.Search
{
    /// <summary>Global search over the Finanças transactions: description, note, category, account(s) and amount.</summary>
    public static class FinanceSearch
    {
        /// <summary>Every matching transaction, best first, then the most recent.</summary>
        public static List<FinanceTransaction> Find(FinanceData data, string? query, bool english)
        {
            var words = SearchText.Words(query);
            if (words.Length == 0) return new List<FinanceTransaction>();
            Money.TryParse(query ?? "", english, out var typedAmount);
            string? Name(string? id, IEnumerable<(string Id, string Name)> list) => id == null ? null : list.FirstOrDefault(x => x.Id == id).Name;
            var cats = data.Categories.Select(c => (c.Id, c.Name)).ToList();
            var accs = data.Accounts.Select(a => (a.Id, a.Name)).ToList();

            return data.Transactions
                .Select(t =>
                {
                    var a = Math.Abs(t.Amount);
                    int score = SearchText.Score(words, t.Description, t.Note,
                        Name(t.CategoryId, cats), Name(t.AccountId, accs), Name(t.ToAccountId, accs),
                        AmountTexts(a));
                    if (score >= 0 && typedAmount != 0 && a == Math.Abs(typedAmount)) score += 10; // "150" puts the R$ 150,00 ones first
                    return (t, score);
                })
                .Where(x => x.score >= 0)
                .OrderByDescending(x => x.score)
                .ThenByDescending(x => x.t.Date)
                .ThenByDescending(x => x.t.CreatedAt)
                .Select(x => x.t)
                .ToList();
        }

        /// <summary>The amount as it may be typed: "1.234,56", "1,234.56", "1234,56", "1234.56".</summary>
        private static string AmountTexts(decimal a) => string.Join(" ",
            a.ToString("N2", PtBr), a.ToString("N2", CultureInfo.InvariantCulture),
            a.ToString("0.00", PtBr), a.ToString("0.00", CultureInfo.InvariantCulture));

        private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    }
}
