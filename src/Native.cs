using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace HelmetDesk
{
    /// <summary>Windows API calls and screen checks used by the windows (rounded corners, restoring a minimized window, saved positions).</summary>
    internal static class Native
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsIconic(IntPtr hwnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hwnd, int cmd);

        public const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsZoomed(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetricsForDpi(int index, uint dpi);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, int flags);

        private const int WM_NCCALCSIZE = 0x0083, SM_CXSIZEFRAME = 32, SM_CYSIZEFRAME = 33, SM_CXPADDEDBORDER = 92, PW_RENDERFULLCONTENT = 2;

        /// <summary>
        /// Keeps the drawing area of a maximized window with our own title bar (WindowChrome) inside the screen.
        /// Windows places a maximized window a few pixels beyond the screen on every side, for a frame that WindowChrome
        /// removes: the drawing area then spilled over the edges and, each time the window was hidden or minimized and shown
        /// again, Windows kept a full-screen surface in video memory (~8 MB at 1080p) until the app quit.
        /// That is the most likely cause of the reports of slow page changes, and of a window showing only its background
        /// color, after a long session.
        /// Call from the constructor (once per window).
        /// </summary>
        public static void FitMaximized(Window w) =>
            w.SourceInitialized += (s, e) => HwndSource.FromHwnd(new WindowInteropHelper(w).Handle)?.AddHook(FitMaximizedHook);

        private static IntPtr FitMaximizedHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_NCCALCSIZE || !IsZoomed(hwnd)) return IntPtr.Zero;
            // lParam starts with the window RECT (left, top, right, bottom); what is left in it becomes the drawing area
            uint dpi = GetDpiForWindow(hwnd);
            int pad = GetSystemMetricsForDpi(SM_CXPADDEDBORDER, dpi);
            int dx = GetSystemMetricsForDpi(SM_CXSIZEFRAME, dpi) + pad, dy = GetSystemMetricsForDpi(SM_CYSIZEFRAME, dpi) + pad;
            Marshal.WriteInt32(lParam, 0, Marshal.ReadInt32(lParam, 0) + dx);
            Marshal.WriteInt32(lParam, 4, Marshal.ReadInt32(lParam, 4) + dy);
            Marshal.WriteInt32(lParam, 8, Marshal.ReadInt32(lParam, 8) - dx);
            Marshal.WriteInt32(lParam, 12, Marshal.ReadInt32(lParam, 12) - dy);
            handled = true;
            return IntPtr.Zero;
        }

        /// <summary>True when Windows has nothing but a background for this window: every line sampled is a single color
        /// (the classic background is a vertical gradient). Asks Windows, since WPF's own render would not show the problem.</summary>
        public static bool LooksBlank(Window w)
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero || !w.IsVisible || IsIconic(hwnd)) return false;
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(w);
            int width = (int)(w.ActualWidth * dpi.DpiScaleX), height = (int)(w.ActualHeight * dpi.DpiScaleY);
            if (width < 100 || height < 100) return false;
            using var bmp = new System.Drawing.Bitmap(width, height);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                var hdc = g.GetHdc();
                bool ok;
                try { ok = PrintWindow(hwnd, hdc, PW_RENDERFULLCONTENT); }
                finally { g.ReleaseHdc(hdc); }
                if (!ok) return false;
            }
            // the outer 20 px are left out (rounded corners, frame)
            for (int y = 20; y < height - 20; y += 12)
            {
                int first = bmp.GetPixel(20, y).ToArgb();
                for (int x = 28; x < width - 20; x += 8)
                    if (bmp.GetPixel(x, y).ToArgb() != first) return false;
            }
            return true;
        }

        /// <summary>True when a window whose top-left corner is at (x, y) would still be reachable (its title bar is on some monitor).
        /// A monitor that was unplugged leaves saved positions pointing at nothing.</summary>
        public static bool OnScreen(double x, double y)
        {
            var vs = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            return vs.Contains(new Point(x + 40, y + 10));
        }

        /// <summary>Asks Windows 11 to draw rounded corners on a borderless window (ignored on Windows 10).</summary>
        public static void Round(Window w)
        {
            try
            {
                var hwnd = new WindowInteropHelper(w).Handle;
                int pref = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref pref, sizeof(int));
            }
            catch { }
        }
    }
}
