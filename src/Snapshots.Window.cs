using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace HelmetDesk
{
    /// <summary>Self-test of the window itself: maximized size, blank window recovery, widget closed from outside.</summary>
    public partial class MainWindow
    {
        [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int L, T, R, B; }
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out NativeRect r);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref NativeRect p);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

        private async Task WindowTests(Action<string, bool> check)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var state = WindowState;

            WindowState = WindowState.Maximized;
            await Task.Delay(500);
            GetClientRect(hwnd, out var client);
            var at = new NativeRect();
            ClientToScreen(hwnd, ref at);
            var area = System.Windows.Forms.Screen.FromHandle(hwnd).WorkingArea;
            check($"maximizada: área de desenho dentro da tela ({at.L},{at.T} {client.R}x{client.B})",
                at.L == area.Left && at.T == area.Top && client.R == area.Width && client.B == area.Height);
            var dpi = VisualTreeHelper.GetDpi(this);
            check($"maximizada: conteúdo do tamanho da área ({Root.ActualWidth}x{Root.ActualHeight})",
                Math.Abs(Root.ActualWidth * dpi.DpiScaleX - client.R) < 2 && Math.Abs(Root.ActualHeight * dpi.DpiScaleY - client.B) < 2);

            check("janela normal não é dada como em branco", !RecoverIfBlank() && RenderOptions.ProcessRenderMode == RenderMode.Default);
            Root.Opacity = 0;
            await Task.Delay(300);
            check("janela em branco é percebida e muda para desenho sem a placa", RecoverIfBlank() && RenderOptions.ProcessRenderMode == RenderMode.SoftwareOnly);
            Root.Opacity = 1;
            await Task.Delay(600);
            check("volta a aparecer, desenhada sem a placa", !Native.LooksBlank(this));
            RenderOptions.ProcessRenderMode = RenderMode.Default;

            WindowState = state;
            await Task.Delay(300);

            // closed by Windows / Alt+F4 (WM_CLOSE), not by its X button
            App.Current.ShowTasksWidget(true);
            var widget = Application.Current.Windows.OfType<TasksWidget>().First();
            await Task.Delay(200);
            SendMessage(new WindowInteropHelper(widget).Handle, 0x0010, IntPtr.Zero, IntPtr.Zero);
            await Task.Delay(200);
            check("widget de tarefas fechado por fora: fecha sem erro", !Application.Current.Windows.OfType<TasksWidget>().Any() && !Store.Data.Settings.TasksWidget);
        }
    }
}
