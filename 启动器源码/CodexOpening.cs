using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace CodexOpening
{
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static readonly string LogFile = BuildPath();

        private static string BuildPath()
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexOpening");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "launcher.log");
            }
            catch { return null; }
        }

        public static void Write(string message)
        {
            if (LogFile == null) return;
            try
            {
                lock (Gate)
                {
                    FileInfo fi = new FileInfo(LogFile);
                    if (fi.Exists && fi.Length > 262144) fi.Delete();
                    File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + message + "\r\n", new UTF8Encoding(false));
                }
            }
            catch { }
        }
    }

    internal static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int LWA_ALPHA = 0x00000002;
        public const int SW_RESTORE = 9;
        public const int SW_SHOW = 5;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint MONITOR_DEFAULTTONEAREST = 2;
        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        public const int DWMWA_CLOAKED = 14;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public RECT rcNormalPosition;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")]
        public static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);
        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);
        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")]
        public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);
        [DllImport("user32.dll")]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);
        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("ole32.dll")]
        public static extern int CoInitializeEx(IntPtr pvReserved, uint dwCoInit);
    }

    internal static class BoundsStore
    {
        private static readonly object Gate = new object();

        private static string BuildPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexOpening");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "bounds.txt");
        }

        public static bool TryLoad(out Native.RECT r)
        {
            r = new Native.RECT();
            try
            {
                string path = BuildPath();
                if (!File.Exists(path)) return false;
                string[] p = File.ReadAllText(path).Split(new char[] { ',', ';', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4) return false;
                int l, t, rr, b;
                if (!Int32.TryParse(p[0], out l) || !Int32.TryParse(p[1], out t) ||
                    !Int32.TryParse(p[2], out rr) || !Int32.TryParse(p[3], out b)) return false;
                if (rr - l < 300 || b - t < 200) return false;

                int vx = Native.GetSystemMetrics(76);
                int vy = Native.GetSystemMetrics(77);
                int vw = Native.GetSystemMetrics(78);
                int vh = Native.GetSystemMetrics(79);
                int cx = (l + rr) / 2;
                int cy = (t + b) / 2;
                if (cx < vx || cx > vx + vw || cy < vy || cy > vy + vh) return false;

                r.Left = l; r.Top = t; r.Right = rr; r.Bottom = b;
                return true;
            }
            catch { return false; }
        }

        public static void Save(Native.RECT r)
        {
            try
            {
                if (r.Right - r.Left < 300 || r.Bottom - r.Top < 200) return;
                lock (Gate)
                {
                    File.WriteAllText(BuildPath(), r.Left + "," + r.Top + "," + r.Right + "," + r.Bottom);
                }
            }
            catch { }
        }
    }

    internal enum ActivateOptions
    {
        None = 0,
        DesignMode = 1,
        NoErrorUI = 2,
        NoSplashScreen = 4
    }

    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IApplicationActivationManager
    {
        [PreserveSig]
        int ActivateApplication(
            [MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
            [MarshalAs(UnmanagedType.LPWStr)] string arguments,
            ActivateOptions options,
            out uint processId);

        [PreserveSig]
        int ActivateForFile(
            [MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
            IntPtr itemArray,
            [MarshalAs(UnmanagedType.LPWStr)] string verb,
            out uint processId);

        [PreserveSig]
        int ActivateForProtocol(
            [MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
            IntPtr itemArray,
            out uint processId);
    }

    [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
    internal class ApplicationActivationManagerClass
    {
    }

    internal static class CodexApp
    {
        public const string Aumid = "OpenAI.Codex_2p2nqsd0c76g0!App";

        private static readonly Dictionary<int, bool> _isCodexCache = new Dictionary<int, bool>();

        private static bool IsCodexProcess(int pid)
        {
            bool cached;
            if (_isCodexCache.TryGetValue(pid, out cached)) return cached;

            bool yes = false;
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    string name = p.ProcessName;
                    if (name == "ChatGPT" || name == "Codex")
                    {
                        string path = null;
                        try { path = p.MainModule.FileName; } catch { }
                        if (String.IsNullOrEmpty(path))
                        {
                            // Fallback for locked-down processes: ChatGPT.exe is the Codex desktop host.
                            yes = name == "ChatGPT";
                        }
                        else
                        {
                            // Match the Codex desktop package, but ignore the bundled Codex CLI
                            // under app\resources so a terminal session never suppresses the intro.
                            yes = path.IndexOf("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) >= 0
                               && path.IndexOf("\\app\\resources\\", StringComparison.OrdinalIgnoreCase) < 0;
                        }
                    }
                }
            }
            catch { yes = false; }
            _isCodexCache[pid] = yes;
            return yes;
        }

        public static bool IsRunning()
        {
            try
            {
                Process[] a = Process.GetProcessesByName("ChatGPT");
                try
                {
                    foreach (Process p in a) if (IsCodexProcess(p.Id)) return true;
                }
                finally { foreach (Process p in a) p.Dispose(); }
                Process[] b = Process.GetProcessesByName("Codex");
                try
                {
                    foreach (Process p in b) if (IsCodexProcess(p.Id)) return true;
                }
                finally { foreach (Process p in b) p.Dispose(); }
            }
            catch { }
            return false;
        }

        public static IntPtr FindMainWindow()
        {
            IntPtr best = IntPtr.Zero;
            long bestScore = long.MinValue;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                try
                {
                    if (!Native.IsWindowVisible(h)) return true;
                    uint pid;
                    Native.GetWindowThreadProcessId(h, out pid);
                    if (!IsCodexProcess((int)pid)) return true;
                    if ((Native.GetWindowLong(h, Native.GWL_EXSTYLE) & Native.WS_EX_TOOLWINDOW) != 0) return true;

                    // A minimised Electron window reports its DWM bounds far off-screen,
                    // so use the restore rectangle when deciding whether this is the main
                    // Codex window. Otherwise a minimised app would be treated as missing.
                    Native.RECT r;
                    if (Native.IsIconic(h))
                    {
                        Native.WINDOWPLACEMENT wp = new Native.WINDOWPLACEMENT();
                        wp.length = Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT));
                        if (Native.GetWindowPlacement(h, ref wp)) r = wp.rcNormalPosition;
                        else GetBounds(h, out r);
                    }
                    else
                    {
                        GetBounds(h, out r);
                    }
                    int w = r.Right - r.Left;
                    int hh = r.Bottom - r.Top;
                    if (w < 300 || hh < 200) return true;
                    if (r.Left < -20000 || r.Top < -20000) return true;

                    StringBuilder sb = new StringBuilder(256);
                    Native.GetClassName(h, sb, 256);
                    string cls = sb.ToString();
                    int len = Native.GetWindowTextLength(h);

                    long score = (long)w * hh;
                    if (cls.IndexOf("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) >= 0) score += 4000000;
                    if (len > 0) score += 1000000;
                    // Cloaked (Task View / other virtual desktop) and minimised windows are still
                    // the real window; keep them as candidates but prefer the visible one.
                    if (IsCloaked(h)) score -= 500000;
                    if (Native.IsIconic(h)) score -= 100000;
                    if (score > bestScore) { bestScore = score; best = h; }
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            return best;
        }

        public static bool IsCloaked(IntPtr h)
        {
            int v;
            if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out v, sizeof(int)) == 0) return v != 0;
            return false;
        }

        public static void GetBounds(IntPtr h, out Native.RECT r)
        {
            r = new Native.RECT();
            if (Native.DwmGetWindowAttribute(h, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(Native.RECT))) != 0)
                Native.GetWindowRect(h, out r);
        }

        // Bring an already running Codex forward. Never starts a second instance:
        // a second activation while Codex is still starting or shutting down is what
        // produces the "Connection for host ID local not found" main-process crash.
        public static bool WaitAndActivate(TimeSpan timeout)
        {
            DateTime deadline = DateTime.UtcNow + timeout;
            while (true)
            {
                IntPtr h = FindMainWindow();
                if (h != IntPtr.Zero)
                {
                    ActivateWindow(h);
                    Log.Write("activate existing window hwnd=" + h.ToInt64());
                    return true;
                }
                if (!IsRunning())
                {
                    Log.Write("codex processes disappeared while waiting");
                    return false;
                }
                if (DateTime.UtcNow >= deadline)
                {
                    Log.Write("no window within timeout; still running -> leave it alone");
                    return true;
                }
                Thread.Sleep(120);
            }
        }

        public static void LaunchAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Native.CoInitializeEx(IntPtr.Zero, 0); } catch { }
                Launch();
            });
        }

        public static bool Launch()
        {
            try
            {
                IApplicationActivationManager mgr = (IApplicationActivationManager)new ApplicationActivationManagerClass();
                uint pid;
                int hr = mgr.ActivateApplication(Aumid, null, ActivateOptions.None, out pid);
                if (hr >= 0 && pid != 0)
                {
                    Log.Write("launched via ActivateApplication pid=" + pid);
                    return true;
                }
                Log.Write("ActivateApplication hr=0x" + hr.ToString("X8") + " pid=" + pid);
            }
            catch (Exception ex)
            {
                Log.Write("ActivateApplication exception: " + ex.Message);
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + Aumid);
                psi.UseShellExecute = true;
                Process.Start(psi);
                Log.Write("launched via explorer fallback");
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("explorer fallback failed: " + ex.Message);
                return false;
            }
        }

        public static void ActivateWindow(IntPtr h)
        {
            try
            {
                if (!Native.IsWindow(h)) return;
                if (Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_RESTORE);
                Native.ShowWindow(h, Native.SW_SHOW);
                if (IsCloaked(h)) Native.SwitchToThisWindow(h, true);
                Native.BringWindowToTop(h);
                Native.SetForegroundWindow(h);
                Thread.Sleep(120);
                Native.RECT r;
                GetBounds(h, out r);
                BoundsStore.Save(r);
            }
            catch { }
        }
    }

    internal sealed class OverlayWindow : Window
    {
        private readonly bool _preview;
        private readonly MediaElement _media;
        private readonly DispatcherTimer _follow;
        private readonly DispatcherTimer _fade;
        private readonly DispatcherTimer _guard;
        private IntPtr _hwnd;
        private IntPtr _codex;
        private Native.RECT _last;
        private bool _hasLast;
        private bool _finishing;
        private int _alpha = 255;
        private long _lastProbe;
        private long _lastBoundsSave;
        private int _curPx, _curPy, _curPw, _curPh;
        private RevealWindow _reveal;

        public OverlayWindow(bool preview)
        {
            _preview = preview;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Brushes.Black;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = 0; Top = 0; Width = 960; Height = 540;
            Title = "Codex";

            _media = new MediaElement();
            _media.LoadedBehavior = MediaState.Manual;
            _media.UnloadedBehavior = MediaState.Manual;
            // The video is rendered at the Codex window's aspect ratio and is sized to
            // the overlay exactly. Fill (rather than UniformToFill) guarantees the
            // tracked window is covered edge-to-edge with no crop or letterboxing.
            _media.Stretch = Stretch.Fill;
            _media.HorizontalAlignment = HorizontalAlignment.Center;
            _media.VerticalAlignment = VerticalAlignment.Center;
            _media.IsMuted = true;
            _media.MediaEnded += OnMediaEnded;
            _media.MediaFailed += OnMediaFailed;
            _media.MediaOpened += delegate { UpdateMediaLayout(); };

            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string video = Path.Combine(dir, "codex-opening.mp4");
            if (File.Exists(video)) _media.Source = new Uri(video, UriKind.Absolute);

            Grid stage = new Grid();
            stage.Background = Brushes.Black;
            stage.ClipToBounds = true;
            stage.Children.Add(_media);
            Content = stage;
            SizeChanged += delegate { UpdateMediaLayout(); };

            _follow = new DispatcherTimer();
            _follow.Interval = TimeSpan.FromMilliseconds(120);
            _follow.Tick += OnFollow;

            _fade = new DispatcherTimer();
            _fade.Interval = TimeSpan.FromMilliseconds(16);
            _fade.Tick += OnFadeTick;

            // MediaEnded can land 100-250ms after the last video frame; poll at 15ms and
            // pre-warm RevealWindow before hand-off so the zoom never pauses on a still.
            _guard = new DispatcherTimer(DispatcherPriority.Render);
            _guard.Interval = TimeSpan.FromMilliseconds(15);
            _guard.Tick += OnGuard;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            int ex = Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE);
            ex |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
            Native.SetWindowLong(_hwnd, Native.GWL_EXSTYLE, ex);
            ApplyInitialBounds();
        }

        private void ApplyInitialBounds()
        {
            Native.POINT pt;
            Native.GetCursorPos(out pt);
            IntPtr mon = Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST);
            Native.MONITORINFO mi = new Native.MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
            Native.GetMonitorInfo(mon, ref mi);
            Native.RECT r = mi.rcWork;
            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;

            if (_preview)
            {
                Native.RECT saved;
                if (BoundsStore.TryLoad(out saved))
                {
                    PlaceCover(saved.Left, saved.Top, saved.Right - saved.Left, saved.Bottom - saved.Top);
                    Log.Write("preview covers saved Codex bounds " + saved.Left + "," + saved.Top + "," + (saved.Right - saved.Left) + "x" + (saved.Bottom - saved.Top));
                    return;
                }

                int pw = Math.Min(w - 160, 1280);
                int ph = (int)(pw * 9.0 / 16.0);
                if (ph > h - 160) { ph = h - 160; pw = (int)(ph * 16.0 / 9.0); }
                int x = r.Left + (w - pw) / 2;
                int y = r.Top + (h - ph) / 2;
                Place(x, y, pw, ph);
            }
            else
            {
                // Never cover the whole desktop. Start at the size/position Codex used
                // last time, then follow the real window as soon as it appears.
                Native.RECT saved;
                if (BoundsStore.TryLoad(out saved))
                {
                    PlaceCover(saved.Left, saved.Top, saved.Right - saved.Left, saved.Bottom - saved.Top);
                    Log.Write("overlay covers saved Codex bounds " + saved.Left + "," + saved.Top + "," + (saved.Right - saved.Left) + "x" + (saved.Bottom - saved.Top));
                    return;
                }

                int pw = Math.Min(1280, Math.Max(480, w - 160));
                int ph = Math.Min(800, Math.Max(360, h - 120));
                pw = Math.Min(pw, w);
                ph = Math.Min(ph, h);
                int x = r.Left + (w - pw) / 2;
                int y = r.Top + (h - ph) / 2;
                Place(x, y, pw, ph);
                Log.Write("overlay uses default window bounds " + pw + "x" + ph);
            }
        }

        private void UpdateMediaLayout()
        {
            double aw = ActualWidth;
            double ah = ActualHeight;
            if (aw <= 0 || ah <= 0) return;
            // Match the overlay (and therefore the real Codex window) exactly.
            // The source keeps its composition centred, so a later resize still
            // fills the window without cropping any of the artwork.
            _media.Width = aw;
            _media.Height = ah;
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            UpdateMediaLayout();
            _playStartedAt = DateTime.UtcNow;
            try { _media.Play(); } catch { }
            if (!_preview) CodexApp.LaunchAsync();
            _follow.Start();
            _guard.Start();
        }

        private void OnFollow(object sender, EventArgs e)
        {
            if (_preview) return;
            if (_codex != IntPtr.Zero && !Native.IsWindow(_codex))
            {
                _codex = IntPtr.Zero;
                _hasLast = false;
            }
            if (_codex == IntPtr.Zero)
            {
                long now = DateTime.UtcNow.Ticks;
                if (now - _lastProbe < TimeSpan.FromMilliseconds(280).Ticks) return;
                _lastProbe = now;
                IntPtr h = CodexApp.FindMainWindow();
                if (h == IntPtr.Zero) return;
                _codex = h;
            }
            Snap();
        }

        private double DpiScale()
        {
            try
            {
                uint dpi = Native.GetDpiForWindow(_hwnd);
                if (dpi > 0) return dpi / 96.0;
            }
            catch { }
            return 1.0;
        }

        private void Place(int x, int y, int w, int h)
        {
            double sc = DpiScale();
            Left = x / sc; Top = y / sc; Width = w / sc; Height = h / sc;
            Native.SetWindowPos(_hwnd, new IntPtr(-1), x, y, w, h, Native.SWP_NOACTIVATE);
            _curPx = x; _curPy = y; _curPw = w; _curPh = h;
        }

        private void PlaceCover(int x, int y, int w, int h)
        {
            // A one-pixel bleed hides the DWM/WPF client-edge seam and guarantees that
            // no part of the real Codex window can peek around the intro overlay.
            const int bleed = 1;
            Place(x - bleed, y - bleed, w + bleed * 2, h + bleed * 2);
        }

        private void PlaceCentered(int srcX, int srcY, int srcW, int srcH)
        {
            Native.POINT pt;
            pt.X = srcX + srcW / 2;
            pt.Y = srcY + srcH / 2;
            IntPtr mon = Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST);
            Native.MONITORINFO mi = new Native.MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
            Native.GetMonitorInfo(mon, ref mi);

            int workW = mi.rcWork.Right - mi.rcWork.Left;
            int workH = mi.rcWork.Bottom - mi.rcWork.Top;
            int w = Math.Min(srcW, workW);
            int h = Math.Min(srcH, workH);
            int x = mi.rcWork.Left + (workW - w) / 2;
            int y = mi.rcWork.Top + (workH - h) / 2;
            Place(x, y, w, h);
        }

        private void Snap()
        {
            if (_codex == IntPtr.Zero) return;
            if (Native.IsIconic(_codex)) return;
            if (CodexApp.IsCloaked(_codex)) return;
            Native.RECT r;
            CodexApp.GetBounds(_codex, out r);
            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;
            if (w < 200 || h < 150) return;
            if (r.Left < -20000) return;
            if (_hasLast && _last.Left == r.Left && _last.Top == r.Top && _last.Right == r.Right && _last.Bottom == r.Bottom) return;
            _last = r; _hasLast = true;
            PlaceCover(r.Left, r.Top, w, h);
            long now = DateTime.UtcNow.Ticks;
            if (now - _lastBoundsSave > TimeSpan.FromSeconds(1).Ticks)
            {
                BoundsStore.Save(r);
                _lastBoundsSave = now;
            }
        }

        // MediaElement reports this clip's NaturalDuration as 14.000s even though the
        // real length is 14.867s, so the position clock is useless for the ending:
        // trusting it hands over ~0.9s early and chops the white bloom off the clip.
        // MediaEnded is accurate, so it drives the hand-off and this guard is only a
        // wall-clock fallback in case the event never arrives.
        private const double ClipSeconds = 10.90;
        private DateTime _playStartedAt = DateTime.MinValue;

        private void EnsureRevealPrewarmed()
        {
            if (_reveal != null) return;
            _reveal = CreateRevealWindow();
            _reveal.PlacePixels(_curPx, _curPy, _curPw, _curPh);
            _reveal.Prewarm();
        }

        private void OnGuard(object sender, EventArgs e)
        {
            if (_finishing) { _guard.Stop(); return; }
            if (_playStartedAt == DateTime.MinValue) return;
            double elapsed = (DateTime.UtcNow - _playStartedAt).TotalSeconds;
            if (_reveal == null && elapsed >= 8.5)
            {
                EnsureRevealPrewarmed();
            }
            if (_media.NaturalDuration.HasTimeSpan && _media.Position >= TimeSpan.FromSeconds(ClipSeconds - 0.025))
            {
                Finish();
                return;
            }
            if (elapsed > ClipSeconds + 0.5)
            {
                Log.Write("media end fallback fired");
                Finish();
            }
        }

        private void OnMediaEnded(object sender, RoutedEventArgs e)
        {
            if (_finishing) return;
            Finish();
        }

        private void OnMediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            Finish();
        }

        private void Finish()
        {
            if (_finishing) return;
            _finishing = true;
            _follow.Stop();
            _guard.Stop();
            if (_codex != IntPtr.Zero && Native.IsWindow(_codex))
            {
                Native.RECT r;
                CodexApp.GetBounds(_codex, out r);
                BoundsStore.Save(r);
            }
            Log.Write("animation finished");

            if (_preview || (_codex != IntPtr.Zero && Native.IsWindow(_codex)))
            {
                StartHandoff();
                return;
            }

            DispatcherTimer wait = new DispatcherTimer();
            wait.Interval = TimeSpan.FromMilliseconds(120);
            int ticks = 0;
            wait.Tick += delegate
            {
                ticks++;
                IntPtr h = CodexApp.FindMainWindow();
                if (h != IntPtr.Zero) _codex = h;
                if (_codex != IntPtr.Zero && Native.IsWindow(_codex))
                {
                    _lastProbe = 0;
                    Snap();
                }
                bool timeout = ticks >= 34;
                bool gone = !CodexApp.IsRunning();
                if (_codex == IntPtr.Zero && !timeout && !gone) return;
                wait.Stop();
                if (gone) { if (_reveal != null) _reveal.Close(); Close(); return; }
                StartHandoff();
            };
            wait.Start();
        }

        private RevealWindow CreateRevealWindow()
        {
            RevealWindow rw = new RevealWindow();
            rw.Done = delegate
            {
                Log.Write("reveal finished");
                IntPtr target = _codex;
                if (!_preview)
                {
                    if (target != IntPtr.Zero && Native.IsWindow(target)) CodexApp.ActivateWindow(target);
                    else
                    {
                        IntPtr h2 = CodexApp.FindMainWindow();
                        if (h2 != IntPtr.Zero) CodexApp.ActivateWindow(h2);
                    }
                }
                Close();
            };
            rw.FirstFrame = delegate { Hide(); };
            return rw;
        }

        // The video stops on the bloom; from here the aperture is drawn natively by a
        // transparent overlay so the real Codex window (not a fake UI) shows through it.
        private void StartHandoff()
        {
            Native.RECT br;
            int hx = _curPx, hy = _curPy, hw = _curPw, hh = _curPh;
            if (_codex != IntPtr.Zero && Native.IsWindow(_codex))
            {
                CodexApp.GetBounds(_codex, out br);
                int w = br.Right - br.Left, h = br.Bottom - br.Top;
                if (w > 200 && h > 150 && br.Left > -20000)
                {
                    hx = br.Left - 1; hy = br.Top - 1; hw = w + 2; hh = h + 2;
                }
            }
            if (_reveal == null) _reveal = CreateRevealWindow();
            _reveal.PlacePixels(hx, hy, hw, hh);
            _reveal.Start();
            Log.Write("handoff to live aperture " + hx + "," + hy + " " + hw + "x" + hh);
        }

        private void StartFade()
        {
            int ex = Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE);
            Native.SetWindowLong(_hwnd, Native.GWL_EXSTYLE, ex | Native.WS_EX_LAYERED);
            Native.SetLayeredWindowAttributes(_hwnd, 0, 255, Native.LWA_ALPHA);
            _alpha = 255;
            _fade.Start();
        }

        private void OnFadeTick(object sender, EventArgs e)
        {
            _alpha -= 22;
            if (_alpha <= 0)
            {
                _fade.Stop();
                _alpha = 0;
                IntPtr target = _codex;
                Close();
                if (!_preview)
                {
                    // Only ever focus an existing window here. Launching from the tail of
                    // the animation can race Codex's own startup/shutdown.
                    if (target != IntPtr.Zero && Native.IsWindow(target)) CodexApp.ActivateWindow(target);
                    else
                    {
                        IntPtr h = CodexApp.FindMainWindow();
                        if (h != IntPtr.Zero) CodexApp.ActivateWindow(h);
                    }
                }
                return;
            }
            Native.SetLayeredWindowAttributes(_hwnd, 0, (byte)_alpha, Native.LWA_ALPHA);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool preview = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--preview", StringComparison.OrdinalIgnoreCase)) preview = true;
            }

            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch { try { Native.SetProcessDPIAware(); } catch { } }

            bool created;
            using (Mutex mutex = new Mutex(true, "CodexOpening.Launcher.SingleInstance", out created))
            {
                if (!created) return;

                if (!preview)
                {
                    Log.Write("launcher start");
                    if (CodexApp.IsRunning())
                    {
                        Log.Write("codex already running -> activate only, no animation");
                        if (CodexApp.WaitAndActivate(TimeSpan.FromSeconds(20))) return;
                        if (CodexApp.IsRunning()) return;
                        Log.Write("codex finished exiting -> treat as cold start");
                    }
                }
                else
                {
                    Log.Write("preview start");
                }

                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string video = Path.Combine(dir, "codex-opening.mp4");
                if (!File.Exists(video))
                {
                    Log.Write("video missing -> plain launch");
                    CodexApp.Launch();
                    return;
                }

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                OverlayWindow w = new OverlayWindow(preview);
                app.Run(w);
                Log.Write("launcher exit");
            }
        }
    }
}
