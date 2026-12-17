using HelmetDesk.Core.Finance;
using Xunit;

namespace HelmetDesk.Tests
{
    public class MoneyMaskTests
    {
        private static string TypeAll(string digits, bool english = false)
        {
            var s = "";
            foreach (var ch in digits) s = MoneyMask.Type(s, ch, english);
            return s;
        }

        [Fact]
        public void Last_two_digits_are_the_cents()
        {
            Assert.Equal("0,01", TypeAll("1"));
            Assert.Equal("0,15", TypeAll("15"));
            Assert.Equal("1,50", TypeAll("150"));
            Assert.Equal("15,00", TypeAll("1500"));
            Assert.Equal("1.234,56", TypeAll("123456"));
            Assert.Equal("1,234.56", TypeAll("123456", english: true));
        }

        [Fact]
        public void Leading_zeros_are_ignored_and_a_typed_zero_shows()
        {
            Assert.Equal("0,00", TypeAll("0"));
            Assert.Equal("0,00", TypeAll("000"));
            Assert.True(Money.TryParse(TypeAll("0"), false, out var zero) && zero == 0);
            Assert.Equal("0,05", TypeAll("005"));
        }

        [Fact]
        public void Backspace_drops_the_last_digit()
        {
            Assert.Equal("1,50", MoneyMask.Backspace("15,00", false));
            Assert.Equal("0,01", MoneyMask.Backspace("0,15", false));
            Assert.Equal("", MoneyMask.Backspace("0,01", false));
            Assert.Equal("", MoneyMask.Backspace("", false));
            Assert.Equal("-0,15", MoneyMask.Backspace("-1,50", false));
        }

        [Fact]
        public void Typing_stops_at_the_limit()
        {
            var full = TypeAll("123456789012");
            Assert.Equal("1.234.567.890,12", full);
            Assert.Equal(full, MoneyMask.Type(full, '9', false));
        }

        [Fact]
        public void Sign_turns_over_and_keeps_while_typing()
        {
            Assert.Equal("-1,50", MoneyMask.ToggleSign("1,50", false));
            Assert.Equal("1,50", MoneyMask.ToggleSign("-1,50", false));
            Assert.Equal("", MoneyMask.ToggleSign("", false));
            Assert.Equal("-15,00", MoneyMask.Type("-1,50", '0', false));
            Assert.Equal("1,50", MoneyMask.Positive("-1,50", false));
        }

        [Fact]
        public void Paste_takes_a_whole_amount_or_appends_digits()
        {
            Assert.Equal("50,00", MoneyMask.Paste("", "50", false, false));
            Assert.Equal("1.234,56", MoneyMask.Paste("", "R$ 1.234,56", false, false));
            Assert.Equal("12,50", MoneyMask.Paste("", "12.5", false, false));
            Assert.Equal("10,00", MoneyMask.Paste("", "-10", false, false));
            Assert.Equal("-10,00", MoneyMask.Paste("", "-10", true, false));
            Assert.Equal("0,12", MoneyMask.Paste("", "abc 1x2", false, false));
        }

        [Fact]
        public void Text_reads_back_with_Money_TryParse()
        {
            foreach (var english in new[] { false, true })
            {
                var s = TypeAll("123456", english);
                Assert.True(Money.TryParse(s, english, out var v));
                Assert.Equal(1234.56m, v);
                Assert.Equal(-123456, MoneyMask.CentsOf("-" + s));
            }
        }

        [Fact]
        public void Normalize_formats_saved_amounts()
        {
            Assert.Equal("12,50", MoneyMask.Normalize("12,5", false, false));
            Assert.Equal("", MoneyMask.Normalize("0,00", false, false));
            Assert.Equal("", MoneyMask.Normalize("", false, false));
            Assert.Equal("-3,00", MoneyMask.Normalize("-3", true, false));
        }
    }
}
