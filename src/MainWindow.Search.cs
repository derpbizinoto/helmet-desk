using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using HelmetDesk.Core.Content;
using HelmetDesk.Core.Finance;
using HelmetDesk.Core.Search;

namespace HelmetDesk
{
    /// <summary>
    /// Global search at the top of the sidebar (Ctrl+K): finds notes, tasks, transactions and, when the Conteúdo tab is on,
    /// content items. Results show in a popup, a few per group; a click (or Enter) opens the item where it lives.
    /// The matching rules are in core/Search (case and accents don't matter; every word must appear).
    /// </summary>
    public partial class MainWindow
    {
        private const int ResultsPerGroup = 5;
        private readonly List<Button> _searchButtons = new();
        private DispatcherTimer _searchTimer;

        /// <summary>Ctrl+K or the compact icon: puts the cursor in the search box (opening a collapsed sidebar first).</summary>
        internal void FocusGlobalSearch()
        {
            if (Store.Data.Settings.SidebarCollapsed) ToggleSidebar();
            Dispatcher.BeginInvoke(new Action(() => { GlobalSearch.Focus(); GlobalSearch.SelectAll(); }), DispatcherPriority.Input);
        }

        /// <summary>The keyboard is in the search box or its results (the window's shortcuts stay out of the way).</summary>
        private bool GlobalSearchHasFocus => GlobalSearch.IsKeyboardFocusWithin || GlobalSearchPopup.IsKeyboardFocusWithin;

        private void GlobalSearchCompact_Click(object sender, RoutedEventArgs e) => FocusGlobalSearch();

        private void GlobalSearch_GotFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (GlobalSearch.Text.Trim().Length > 0) ShowGlobalResults();
        }

        private void GlobalSearch_Changed(object sender, TextChangedEventArgs e)
        {
            // a short pause while typing, so big data sets don't redraw on every key
            _searchTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(120), DispatcherPriority.Background, (s, a) =>
            {
                _searchTimer.Stop();
                ShowGlobalResults();
            }, Dispatcher);
            _searchTimer.Stop();
            _searchTimer.Start();
        }

        private void GlobalSearchPopup_Closed(object sender, EventArgs e) => _searchButtons.Clear();

        private void GlobalSearch_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Escape:
                    if (GlobalSearchPopup.IsOpen) GlobalSearchPopup.IsOpen = false;
                    else if (GlobalSearch.Text.Length > 0) GlobalSearch.Clear();
                    else Keyboard.ClearFocus();
                    e.Handled = true;
                    break;
                case Key.Down:
                    if (!GlobalSearchPopup.IsOpen) ShowGlobalResults();
                    if (_searchButtons.Count > 0) _searchButtons[0].Focus();
                    e.Handled = true;
                    break;
                case Key.Enter:
                    _searchTimer?.Stop();
                    ShowGlobalResults();
                    if (_searchButtons.Count > 0) _searchButtons[0].RaiseEvent(new RoutedEventArgs(ButtonBase_Click));
                    e.Handled = true;
                    break;
            }
        }

        private static readonly RoutedEvent ButtonBase_Click = System.Windows.Controls.Primitives.ButtonBase.ClickEvent;

        private void SearchResult_KeyDown(object sender, KeyEventArgs e)
        {
            int i = _searchButtons.IndexOf((Button)sender);
            if (e.Key == Key.Down) { if (i < _searchButtons.Count - 1) _searchButtons[i + 1].Focus(); e.Handled = true; }
            else if (e.Key == Key.Up) { (i > 0 ? (UIElement)_searchButtons[i - 1] : GlobalSearch).Focus(); e.Handled = true; }
            else if (e.Key == Key.Escape) { GlobalSearchPopup.IsOpen = false; GlobalSearch.Focus(); e.Handled = true; }
        }

        // ================= results =================

        private void ShowGlobalResults()
        {
            var query = GlobalSearch.Text.Trim();
            GlobalResults.Children.Clear();
            _searchButtons.Clear();
            if (query.Length == 0) { GlobalSearchPopup.IsOpen = false; return; }

            var words = SearchText.Words(query);
            var items = Store.Data.Items
                .Select(it => (it, score: SearchText.Score(words, it.Title, it.Body, it.LabelName, string.Join("\n", it.Checklist.Select(c => c.Text)))))
                .Where(x => x.score >= 0)
                .OrderByDescending(x => x.score).ThenBy(x => x.it.Done).ThenByDescending(x => x.it.UpdatedAt)
                .Select(x => x.it).ToList();
            var notes = items.Where(i => i.IsNote).ToList();
            var tasks = items.Where(i => i.IsTask).ToList();
            var txs = FinanceSearch.Find(Store.Data.Finance, query, L.IsEnglish);
            var contents = Store.Data.Settings.ContentPanel ? ContentSearch.Find(ContentView.SearchData, query) : new List<ContentItem>();

            AddGroup(T("NOTAS"), notes, n => ItemRow(n, "I.Note"), () => ShowAllInPage(NavNotes, query));
            AddGroup(T("TAREFAS"), tasks, t => ItemRow(t, "I.Tasks"), () => ShowAllInPage(NavTasks, query));
            AddGroup(T("FINANÇAS"), txs, TxRow, null);
            AddGroup(T("CONTEÚDO"), contents, ContentRow, null);

            if (GlobalResults.Children.Count == 0)
                GlobalResults.Children.Add(new TextBlock
                {
                    Text = TF("Nada encontrado para “{0}”.", query), Style = Ui.St("Muted"),
                    Margin = new Thickness(10, 8, 10, 8), TextWrapping = TextWrapping.Wrap
                });
            GlobalSearchPopup.IsOpen = GlobalSearch.IsKeyboardFocusWithin || GlobalSearchPopup.IsKeyboardFocusWithin;
        }

        private void AddGroup<TItem>(string title, List<TItem> found, Func<TItem, Button> row, Action showAll)
        {
            if (found.Count == 0) return;
            GlobalResults.Children.Add(new TextBlock
            {
                Text = $"{title}  ·  {found.Count}", Style = Ui.St("Overline"),
                Margin = new Thickness(10, GlobalResults.Children.Count == 0 ? 6 : 14, 10, 4)
            });
            foreach (var x in found.Take(ResultsPerGroup)) Add(row(x));
            int rest = found.Count - ResultsPerGroup;
            if (rest <= 0) return;
            if (showAll != null)
            {
                var more = MakeResult(null, new TextBlock { Text = TF("Ver todos os {0} na página", found.Count), Foreground = Ui.Res("Text2"), FontSize = 12.5 }, showAll);
                Add(more);
            }
            else
                GlobalResults.Children.Add(new TextBlock { Text = TN(rest, "+ {0} resultado", "+ {0} resultados"), Style = Ui.St("Muted"), Margin = new Thickness(10, 2, 10, 2) });
        }

        private void Add(Button b)
        {
            GlobalResults.Children.Add(b);
            _searchButtons.Add(b);
        }

        private Button ItemRow(Item it, string icon)
        {
            string sub = it.IsTask
                ? string.Join(" · ", new[] { Dates.Friendly(it.Date, it.Time), it.Done ? T("Concluída") : "", it.LabelName }.Where(s => s.Length > 0))
                : string.Join(" · ", new[] { FirstLine(it.Body), it.LabelName }.Where(s => s.Length > 0));
            var text = TwoLines(it.DisplayTitle, sub, it.IsTask && it.Done);
            return MakeResult(icon, text, () => OpenFromSearch(it), it);
        }

        private Button TxRow(FinanceTransaction t)
        {
            var f = Store.Data.Finance;
            var cat = f.Categories.FirstOrDefault(c => c.Id == t.CategoryId);
            var acc = f.Accounts.FirstOrDefault(a => a.Id == t.AccountId);
            string title = t.Description.Trim().Length > 0 ? t.Description : (cat?.Name ?? T("Sem descrição"));
            string sub = string.Join(" · ", new[] { Dates.Friendly(t.Date, null), cat?.Name ?? "", acc?.Name ?? "" }.Where(s => s.Length > 0));
            var content = new DockPanel();
            var amount = new TextBlock
            {
                Text = t.Kind switch { TxKind.Income => "+" + Money.Format(t.Amount), TxKind.Expense => "-" + Money.Format(t.Amount), _ => Money.Format(t.Amount) },
                Foreground = t.Kind == TxKind.Income ? Ui.Res("Success") : t.Kind == TxKind.Transfer ? Ui.Res("Text2") : Ui.Res("Text"),
                FontWeight = FontWeights.Medium, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(amount, Dock.Right);
            content.Children.Add(amount);
            content.Children.Add(TwoLines(title, sub, false));
            return MakeResult("I.Wallet", content, () => OpenFromSearch(t), t);
        }

        private Button ContentRow(ContentItem c)
        {
            var data = ContentView.SearchData;
            var channel = data.Channels.FirstOrDefault(x => x.Id == c.ChannelId)?.Name ?? "";
            string sub = string.Join(" · ", new[] { channel, ContentPanelViewModel.StageLabel(c.Stage) }.Where(s => s.Length > 0));
            return MakeResult("I.Video", TwoLines(c.Title.Trim().Length > 0 ? c.Title : T("Sem título"), sub, false), () => OpenFromSearch(c), c);
        }

        private static FrameworkElement TwoLines(string title, string sub, bool strike)
        {
            var p = new StackPanel();
            var t = new TextBlock { Text = title, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
            if (strike) { t.TextDecorations = TextDecorations.Strikethrough; t.Foreground = Ui.Res("Text2"); }
            p.Children.Add(t);
            if (sub.Length > 0) p.Children.Add(new TextBlock { Text = sub, Style = Ui.St("Muted"), FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) });
            return p;
        }

        /// <summary>A result row; <paramref name="result"/> (the item it opens) goes in Tag, for the self-test.</summary>
        private Button MakeResult(string icon, FrameworkElement body, Action open, object result = null)
        {
            var content = new DockPanel();
            if (icon != null)
            {
                var ic = new Icon { Data = Ui.Geo(icon), Foreground = Ui.Res("Text2"), Width = 15, Height = 15, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(ic, Dock.Left);
                content.Children.Add(ic);
            }
            content.Children.Add(body);
            var b = new Button
            {
                Style = Ui.St("GhostButton"), Foreground = Ui.Res("Text"), FontWeight = FontWeights.Normal, Padding = new Thickness(10, 6, 10, 6),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch, Content = content, Tag = result
            };
            b.Click += (s, e) => { GlobalSearchPopup.IsOpen = false; open(); };
            b.PreviewKeyDown += SearchResult_KeyDown;
            return b;
        }

        private static string FirstLine(string body)
        {
            var s = LinkText.Friendly((body ?? "").Trim());
            int nl = s.IndexOfAny(new[] { '\r', '\n' });
            return nl >= 0 ? s.Substring(0, nl).Trim() : s;
        }

        // ================= opening =================

        private void OpenFromSearch(Item it)
        {
            var nav = it.IsTask ? NavTasks : NavNotes;
            if (nav.IsChecked != true) nav.IsChecked = true;
            OpenItem(it);
        }

        private void OpenFromSearch(FinanceTransaction t)
        {
            if (NavFinance.IsChecked != true) NavFinance.IsChecked = true;
            FinanceView.OpenFromSearch(t);
        }

        private void OpenFromSearch(ContentItem c)
        {
            if (NavContent.IsChecked != true) NavContent.IsChecked = true;
            ContentView.OpenFromSearch(c);
        }

        /// <summary>"Ver todos": the notes or tasks page, filtered by the same words (every status, for tasks).</summary>
        private void ShowAllInPage(RadioButton nav, string query)
        {
            if (nav.IsChecked != true) nav.IsChecked = true;
            if (nav == NavTasks) StatusAll.IsChecked = true;
            SearchBox.Text = query;
            SearchBox.Focus();
            SearchBox.CaretIndex = SearchBox.Text.Length;
        }
    }
}
