using System;
using System.Linq;
using HelmetDesk.Core.Content;
using HelmetDesk.Core.Finance;
using HelmetDesk.Core.Search;
using Xunit;

namespace HelmetDesk.Tests
{
    public class SearchTests
    {
        [Fact]
        public void Case_and_accents_do_not_matter()
        {
            var w = SearchText.Words("ACAI");
            Assert.True(SearchText.Score(w, "Comprar açaí") >= 0);
            Assert.Equal(-1, SearchText.Score(w, "Comprar banana"));
        }

        [Fact]
        public void Every_word_must_appear_somewhere()
        {
            var w = SearchText.Words("roteiro video");
            Assert.True(SearchText.Score(w, "Roteiro", "gravar o vídeo amanhã") >= 0);
            Assert.Equal(-1, SearchText.Score(w, "Roteiro", "texto"));
            Assert.Equal(-1, SearchText.Score(SearchText.Words("   "), "x"));
        }

        [Fact]
        public void Title_matches_rank_higher()
        {
            var w = SearchText.Words("mercado");
            Assert.True(SearchText.Score(w, "Mercado") > SearchText.Score(w, "Compras", "ir ao mercado"));
        }

        private static FinanceData Data()
        {
            var d = new FinanceData();
            var food = new Category { Name = "Alimentação" };
            var acc = new Account { Name = "Nubank" };
            d.Categories.Add(food);
            d.Accounts.Add(acc);
            d.Transactions.Add(new FinanceTransaction { Description = "Mercado", Amount = 150m, CategoryId = food.Id, AccountId = acc.Id, Date = new DateTime(2026, 3, 1) });
            d.Transactions.Add(new FinanceTransaction { Description = "Padaria", Amount = 1150m, Note = "pão de queijo", Date = new DateTime(2026, 4, 1) });
            d.Transactions.Add(new FinanceTransaction { Description = "Aluguel", Amount = 2000m, Date = new DateTime(2026, 5, 1) });
            return d;
        }

        [Fact]
        public void Finance_search_reads_description_note_category_account()
        {
            var d = Data();
            Assert.Equal("Mercado", FinanceSearch.Find(d, "alimentacao", false).Single().Description);
            Assert.Equal("Mercado", FinanceSearch.Find(d, "nubank", false).Single().Description);
            Assert.Equal("Padaria", FinanceSearch.Find(d, "queijo", false).Single().Description);
            Assert.Empty(FinanceSearch.Find(d, "", false));
        }

        [Fact]
        public void Finance_search_by_amount_puts_the_exact_one_first()
        {
            var d = Data();
            var found = FinanceSearch.Find(d, "150", false);
            Assert.Equal(new[] { "Mercado", "Padaria" }, found.Select(t => t.Description));
            Assert.Equal("Padaria", FinanceSearch.Find(d, "1.150,00", false).Single().Description);
            Assert.Equal("Padaria", FinanceSearch.Find(d, "1,150.00", true).Single().Description);
        }

        [Fact]
        public void Content_search_reads_title_notes_and_channel()
        {
            var d = new ContentData();
            var yt = new Channel { Name = "YouTube" };
            d.Channels.Add(yt);
            d.Items.Add(new ContentItem { Title = "Review do capacete", ChannelId = yt.Id, Notes = "gravar à tarde" });
            d.Items.Add(new ContentItem { Title = "Thread sobre café", ChannelId = Guid.NewGuid() });
            Assert.Equal("Review do capacete", ContentSearch.Find(d, "youtube").Single().Title);
            Assert.Equal("Review do capacete", ContentSearch.Find(d, "a tarde").Single().Title);
            Assert.Equal("Thread sobre café", ContentSearch.Find(d, "CAFE").Single().Title);
        }
    }
}
