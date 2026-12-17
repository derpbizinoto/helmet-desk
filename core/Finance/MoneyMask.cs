using System;

namespace HelmetDesk.Core.Finance
{
    /// <summary>
    /// Cents mask of the amount boxes: the user types only digits and the last two are the cents
    /// (1 → "0,01", 15 → "0,15", 150 → "1,50", 1500 → "15,00"). Separators follow the language ("1.234,56" / "1,234.56").
    /// Zero shows as an empty box, so its placeholder ("0,00") appears (unless the user typed a 0). The WPF side is src/MoneyBox.cs;
    /// the text it produces is read back with <see cref="Money.TryParse(string, out decimal)"/> as before.
    /// </summary>
    public static class MoneyMask
    {
        /// <summary>At most 12 digits (999.999.999,99): enough for any personal amount, far from overflowing.</summary>
        public const int MaxDigits = 12;

        /// <summary>The amount in cents of a box's text: every digit counts, a leading "-" makes it negative.</summary>
        public static long CentsOf(string? text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            long cents = 0;
            int digits = 0;
            foreach (var ch in text)
            {
                if (ch < '0' || ch > '9') continue;
                if (digits == 0 && ch == '0') continue;
                if (digits == MaxDigits) break;
                cents = cents * 10 + (ch - '0');
                digits++;
            }
            return text.TrimStart().StartsWith("-") ? -cents : cents;
        }

        /// <summary>The text for an amount in cents; zero is "".</summary>
        public static string Text(long cents, bool english)
        {
            if (cents == 0) return "";
            var s = Plain(Math.Abs(cents) / 100m, english);
            return cents < 0 ? "-" + s : s;
        }

        public static string Text(long cents) => Text(cents, L.IsEnglish);

        /// <summary>
        /// A digit typed at the end: everything moves one place to the left. Beyond <see cref="MaxDigits"/> it is ignored.
        /// A typed zero on an empty box shows "0,00", so a real balance of zero can be entered.
        /// </summary>
        public static string Type(string? current, char digit, bool english)
        {
            if (digit < '0' || digit > '9') return Text(CentsOf(current), english);
            var cents = CentsOf(current);
            var abs = Math.Abs(cents);
            if (abs.ToString().Length >= MaxDigits && abs != 0) return Text(cents, english);
            var next = abs * 10 + (digit - '0');
            return next == 0 ? Plain(0, english) : Text(cents < 0 ? -next : next, english);
        }

        /// <summary>Backspace: the last digit goes and everything moves one place to the right.</summary>
        public static string Backspace(string? current, bool english)
        {
            var cents = CentsOf(current);
            return Text(cents / 10, english);
        }

        /// <summary>"-" turns the sign over (only in boxes that take negative amounts); nothing happens to zero.</summary>
        public static string ToggleSign(string? current, bool english) => Text(-CentsOf(current), english);

        /// <summary>"+" makes the amount positive.</summary>
        public static string Positive(string? current, bool english) => Text(Math.Abs(CentsOf(current)), english);

        /// <summary>
        /// Pasted text. A full amount ("1.234,56", "R$ 50", "12.5") is taken as it is, so "50" is 50,00 and not 0,50;
        /// anything else keeps only its digits, typed after the current ones. In a box without negatives the sign is dropped.
        /// </summary>
        public static string Paste(string? current, string? pasted, bool allowNegative, bool english)
        {
            if (string.IsNullOrWhiteSpace(pasted)) return Text(CentsOf(current), english);
            if (Money.TryParse(pasted, english, out var value) && Math.Abs(value) < 10_000_000_000m)
            {
                var c = (long)Math.Round(value * 100m, MidpointRounding.AwayFromZero);
                return Text(allowNegative ? c : Math.Abs(c), english);
            }
            var s = current ?? "";
            foreach (var ch in pasted)
                if (ch >= '0' && ch <= '9') s = Type(s, ch, english);
            return s;
        }

        /// <summary>Puts any text (a saved amount, a suggestion) into the mask's format: "12.5" → "12,50", "0" → "".</summary>
        public static string Normalize(string? text, bool allowNegative, bool english)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            return Paste("", text, allowNegative, english);
        }

        private static string Plain(decimal value, bool english) =>
            value.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo(english ? "en-US" : "pt-BR"));
    }
}
