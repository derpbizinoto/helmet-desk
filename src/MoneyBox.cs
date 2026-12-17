using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HelmetDesk.Core.Finance;

namespace HelmetDesk
{
    /// <summary>
    /// Cents mask for amount boxes (local:MoneyBox.Mask="True"): only digits are typed and the last two are the cents,
    /// no comma needed (1500 → "15,00"). Backspace drops the last digit; with AllowNegative, "-" turns the sign over.
    /// The rules live in core/Finance/MoneyMask.cs; the box's Text stays readable by Money.TryParse.
    /// </summary>
    public static class MoneyBox
    {
        public static readonly DependencyProperty MaskProperty = DependencyProperty.RegisterAttached(
            "Mask", typeof(bool), typeof(MoneyBox), new PropertyMetadata(false, OnMaskChanged));
        public static bool GetMask(DependencyObject o) => (bool)o.GetValue(MaskProperty);
        public static void SetMask(DependencyObject o, bool v) => o.SetValue(MaskProperty, v);

        public static readonly DependencyProperty AllowNegativeProperty = DependencyProperty.RegisterAttached(
            "AllowNegative", typeof(bool), typeof(MoneyBox), new PropertyMetadata(false));
        public static bool GetAllowNegative(DependencyObject o) => (bool)o.GetValue(AllowNegativeProperty);
        public static void SetAllowNegative(DependencyObject o, bool v) => o.SetValue(AllowNegativeProperty, v);

        private static void OnMaskChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not TextBox tb) return;
            if ((bool)e.NewValue)
            {
                tb.PreviewTextInput += OnTextInput;
                tb.PreviewKeyDown += OnKeyDown;
                DataObject.AddPastingHandler(tb, OnPaste);
                tb.AllowDrop = false;
                tb.IsUndoEnabled = false;
                InputMethod.SetIsInputMethodEnabled(tb, false);
            }
            else
            {
                tb.PreviewTextInput -= OnTextInput;
                tb.PreviewKeyDown -= OnKeyDown;
                DataObject.RemovePastingHandler(tb, OnPaste);
            }
        }

        /// <summary>The text the next keystroke works on: a whole selection is replaced, as in any text box.</summary>
        private static string Base(TextBox tb) =>
            tb.Text.Length > 0 && tb.SelectionLength >= tb.Text.Length ? "" : tb.Text;

        private static void Put(TextBox tb, string text)
        {
            if (tb.Text != text) tb.Text = text;
            tb.CaretIndex = tb.Text.Length;
            tb.SelectionLength = 0;
        }

        private static void OnTextInput(object sender, TextCompositionEventArgs e)
        {
            var tb = (TextBox)sender;
            e.Handled = true;
            bool en = L.IsEnglish;
            foreach (var ch in e.Text)
            {
                if (ch >= '0' && ch <= '9') Put(tb, MoneyMask.Type(Base(tb), ch, en));
                else if (ch == '-' && GetAllowNegative(tb)) Put(tb, MoneyMask.ToggleSign(tb.Text, en));
                else if (ch == '+') Put(tb, MoneyMask.Positive(tb.Text, en));
            }
        }

        private static void OnKeyDown(object sender, KeyEventArgs e)
        {
            var tb = (TextBox)sender;
            bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            switch (e.Key)
            {
                case Key.Back:
                case Key.Delete:
                    Put(tb, tb.SelectionLength > 0 && tb.SelectionLength >= tb.Text.Length || ctrl ? "" : MoneyMask.Backspace(tb.Text, L.IsEnglish));
                    e.Handled = true;
                    break;
                case Key.Space:
                    e.Handled = true;
                    break;
                case Key.X when ctrl:
                    if (tb.Text.Length > 0) { Clipboard.SetText(tb.Text); Put(tb, ""); }
                    e.Handled = true;
                    break;
            }
        }

        private static void OnPaste(object sender, DataObjectPastingEventArgs e)
        {
            var tb = (TextBox)sender;
            e.CancelCommand();
            if (!e.DataObject.GetDataPresent(DataFormats.UnicodeText)) return;
            var text = e.DataObject.GetData(DataFormats.UnicodeText) as string;
            Put(tb, MoneyMask.Paste(Base(tb), text, GetAllowNegative(tb), L.IsEnglish));
        }
    }
}
