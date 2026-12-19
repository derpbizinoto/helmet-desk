using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace HelmetDesk
{
    public partial class MainWindow
    {
        [DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr process, int flags);

        /// <summary>Developer aid: days of use in a few minutes (run with --soak &lt;file&gt;). With the window maximized and the real
        /// transitions, each round tours the pages, hides/shows, minimizes/restores and opens the side panel, then writes memory
        /// (video memory included: it does not show up in the others), handles and page times. Nothing should grow from round to round.
        /// HELMETDESK_SOAK = number of rounds (default 8).</summary>
        public async Task Soak(string file)
        {
            int rounds = int.TryParse(Environment.GetEnvironmentVariable("HELMETDESK_SOAK"), out var n) ? n : 8;
            SoundService.Muted = true;
            Motion.ReducedOverride = false;
            WindowState = WindowState.Maximized;
            await Task.Delay(500);
            var nav = new[] { NavToday, NavNotes, NavTasks, NavCalendar, NavFinance, NavContent, NavSettings }.Where(x => x.IsVisible).ToArray();
            File.WriteAllText(file, $"tema {ThemeManager.Current}, tier {RenderCapability.Tier >> 16}, {Store.Data.Items.Count} itens\n");
            var proc = Process.GetCurrentProcess();
            bool blank = false;
            double firstVideo = 0, lastVideo = 0;
            for (int r = 1; r <= rounds; r++)
            {
                var times = new double[nav.Length];
                for (int k = 0; k < 4; k++)
                    for (int i = 0; i < nav.Length; i++)
                    {
                        var sw = Stopwatch.StartNew();
                        nav[i].IsChecked = true;
                        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
                        times[i] += sw.Elapsed.TotalMilliseconds;
                        await Task.Delay(k % 2 == 0 ? 260 : 60); // also leaves pages in the middle of their transition
                        if (_view == "tasks" && Tasks.FirstOrDefault() is Item it) { OpenItem(it); await Task.Delay(150); CloseByUser(); }
                        if (k % 3 == 0) Refresh();
                    }
                for (int k = 0; k < 10; k++)
                {
                    Hide(); await Task.Delay(50);
                    App.Current.ShowMain(); await Task.Delay(k % 2 == 0 ? 300 : 30);
                    WindowState = WindowState.Minimized; await Task.Delay(50);
                    App.Current.ShowMain(); await Task.Delay(k % 2 == 0 ? 300 : 30);
                }
                await Task.Delay(500);
                blank |= Native.LooksBlank(this);
                proc.Refresh();
                lastVideo = VideoMemory();
                if (r == Math.Min(2, rounds)) firstVideo = lastVideo; // the first round still fills the caches
                File.AppendAllText(file, $"rodada {r,3}: vídeo {lastVideo:0} MB, privada {proc.PrivateMemorySize64 / 1048576.0:0} MB, gerenciada {GC.GetTotalMemory(false) / 1048576.0:0} MB, " +
                    $"GDI {GetGuiResources(proc.Handle, 0)}, USER {GetGuiResources(proc.Handle, 1)}, handles {proc.HandleCount}, em branco {blank} | " +
                    string.Join(" ", nav.Select((x, i) => $"{x.Tag}={times[i] / 4:0}ms")) + "\n");
            }
            proc.Refresh();
            var cpu = proc.TotalProcessorTime;
            await Task.Delay(5000);
            proc.Refresh();
            File.AppendAllText(file, $"parado 5 s: CPU {(proc.TotalProcessorTime - cpu).TotalMilliseconds:0} ms\n" +
                (blank || lastVideo - firstVideo > 60 ? "FAIL" : "OK") + $" vídeo {firstVideo:0} -> {lastVideo:0} MB\n");
        }

        /// <summary>Dedicated video memory of this process, in MB (the counter Task Manager uses); -1 when not available.</summary>
        private static double VideoMemory()
        {
            try
            {
                double sum = 0;
                foreach (var i in new PerformanceCounterCategory("GPU Process Memory").GetInstanceNames().Where(x => x.StartsWith($"pid_{Environment.ProcessId}_")))
                    using (var c = new PerformanceCounter("GPU Process Memory", "Dedicated Usage", i)) sum += c.NextValue();
                return sum / 1048576.0;
            }
            catch { return -1; }
        }
    }
}
