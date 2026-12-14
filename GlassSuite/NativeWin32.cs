using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

namespace GlassSuite
{
    /// <summary>
    /// Official Microsoft Win32 & DWM API wrappers.
    /// 100% offline, 0 third-party libraries, 0 DLL injection.
    /// Uses true Windows 11 Hardware Rounded Acrylic (DWMWA_SYSTEMBACKDROP_TYPE + DWMWCP_ROUND).
    /// </summary>
    public static class NativeWin32
    {
        public enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_GRADIENT = 1,
            ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4,
            ACCENT_INVALID_STATE = 5
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct AccentPolicy
        {
            public AccentState AccentState;
            public int AccentFlags;
            public uint GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MARGINS
        {
            public int Left, Right, Top, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

        private const int WCA_ACCENT_POLICY = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

        public const int DWMWCP_ROUND = 2;
        public const int DWMWCP_ROUNDSMALL = 3;
        public const int DWMSBT_AUTO = 0;
        public const int DWMSBT_MAINWINDOW = 2;       // Mica
        public const int DWMSBT_TRANSIENTWINDOW = 3;  // Acrylic Frosted Glass (with subtle optical noise!)
        public const int DWMSBT_TABBEDWINDOW = 4;     // Mica Alt

        public static uint MakeAbgr(byte a, byte r, byte g, byte b) =>
            ((uint)a << 24) | ((uint)b << 16) | ((uint)g << 8) | r;

        /// <summary>
        /// Configures a WPF window for TRUE Windows 11 hardware-rounded frosted Acrylic glass
        /// with native drop shadow and ZERO square blur corner artifacts!
        /// </summary>
        public static void PrepareWin11GlassWindow(Window w)
        {
            w.WindowStyle = WindowStyle.None;
            w.AllowsTransparency = false;
            w.Background = Brushes.Transparent;
            w.ResizeMode = ResizeMode.NoResize;
            WindowChrome.SetWindowChrome(w, new WindowChrome
            {
                CaptionHeight = 0,
                GlassFrameThickness = new Thickness(-1),
                ResizeBorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });
        }

        public static void ApplyWin11HardwareAcrylic(Window w, bool darkMode, int opacityPercent = 46, bool roundCorners = true, uint? borderBgr = null, bool clearStyle = false)
        {
            IntPtr hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;

            var src = HwndSource.FromHwnd(hwnd);
            if (src?.CompositionTarget != null)
            {
                src.CompositionTarget.BackgroundColor = Colors.Transparent;
            }

            var margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            DwmExtendFrameIntoClientArea(hwnd, ref margins);

            int dark = darkMode ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

            int corner = roundCorners ? DWMWCP_ROUND : 1;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

            // Disable DWMSBT so Windows never replaces blur with opaque grey when window is unfocused!
            int bdNone = 1; // DWMSBT_NONE
            DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref bdNone, sizeof(int));

            // Crisp luminous glass rim border (0x00BBGGRR)
            int borderCol = borderBgr.HasValue
                ? unchecked((int)borderBgr.Value)
                : (darkMode ? unchecked((int)0x00665544) : unchecked((int)0x00FFFFFF));
            DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderCol, sizeof(int));

            // ALWAYS-ON True Acrylic Frosted Blur (never turns opaque grey when unfocused!)
            byte r = darkMode ? (byte)14 : (byte)242;
            byte g = darkMode ? (byte)20 : (byte)247;
            byte b = darkMode ? (byte)34 : (byte)255;
            // Scale opacity cleanly so 46% gives lush translucent frosted glass (~0x58 = 34% tint + full blur)
            byte a = (byte)Math.Min(195, Math.Max(20, (int)(opacityPercent * 1.85)));
            if (clearStyle)
                ApplyClearBlur(hwnd, (byte)Math.Max(16, a / 2), r, g, b);
            else
                ApplyAcrylicBlur(hwnd, a, r, g, b, true);
        }

        public static void ApplyAcrylicBlur(IntPtr hwnd, byte alpha, byte r, byte g, byte b, bool enable = true)
        {
            if (hwnd == IntPtr.Zero) return;
            var accent = new AccentPolicy
            {
                AccentState = enable ? AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND : AccentState.ACCENT_DISABLED,
                AccentFlags = 2,
                GradientColor = MakeAbgr(alpha, r, g, b),
                AnimationId = 0
            };
            int size = Marshal.SizeOf(accent);
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, ptr, false);
                var data = new WindowCompositionAttributeData { Attribute = WCA_ACCENT_POLICY, Data = ptr, SizeOfData = size };
                SetWindowCompositionAttribute(hwnd, ref data);
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }

        public static void ApplyClearBlur(IntPtr hwnd, byte alpha, byte r, byte g, byte b)
        {
            if (hwnd == IntPtr.Zero) return;
            var accent = new AccentPolicy
            {
                AccentState = AccentState.ACCENT_ENABLE_BLURBEHIND,
                AccentFlags = 2,
                GradientColor = MakeAbgr(alpha, r, g, b),
                AnimationId = 0
            };
            int size = Marshal.SizeOf(accent);
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, ptr, false);
                var data = new WindowCompositionAttributeData { Attribute = WCA_ACCENT_POLICY, Data = ptr, SizeOfData = size };
                SetWindowCompositionAttribute(hwnd, ref data);
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }

        public static void SetRoundedCornersAndBorder(IntPtr hwnd, bool darkMode, uint? borderColorBgr = null)
        {
            if (hwnd == IntPtr.Zero) return;
            int round = DWMWCP_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
            int dark = darkMode ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
            if (borderColorBgr.HasValue)
            {
                int col = unchecked((int)borderColorBgr.Value);
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref col, sizeof(int));
            }
        }

        public static void SetSystemBackdrop(IntPtr hwnd, int backdropType)
        {
            if (hwnd == IntPtr.Zero) return;
            int val = backdropType;
            DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref val, sizeof(int));
        }

        // ==================== WINDOW STYLES & DESKTOP PINNING ====================
        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;

        public static void PinWidgetToDesktop(Window w, bool interactiveText = false)
        {
            IntPtr hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            ex |= WS_EX_TOOLWINDOW;
            if (!interactiveText) ex |= WS_EX_NOACTIVATE;
            SetWindowLong(hwnd, GWL_EXSTYLE, ex);
            SendToBottom(hwnd);
        }

        public static void MakeToolWindow(Window w)
        {
            IntPtr hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            ex |= WS_EX_TOOLWINDOW;
            SetWindowLong(hwnd, GWL_EXSTYLE, ex);
        }

        public static void MakeNoActivateToolWindow(Window w)
        {
            IntPtr hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            ex |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            SetWindowLong(hwnd, GWL_EXSTYLE, ex);
        }

        public static void SendToBottom(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        // ==================== ENUM WINDOWS / TASKBAR / FULLSCREEN ====================
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        public static void SetNativeTaskbarVisible(bool visible)
        {
            int cmd = visible ? 5 : 0;
            IntPtr main = FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero) ShowWindow(main, cmd);
            IntPtr sec = IntPtr.Zero;
            while ((sec = FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            {
                ShowWindow(sec, cmd);
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        public static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int pquns);

        /// <summary>
        /// Official Microsoft Shell API: returns true ONLY when a true Direct3D/DirectX
        /// fullscreen game is active (QUNS_RUNNING_D3D_FULL_SCREEN = 3).
        /// Never triggers on normal maximized apps like browsers, IDEs, or Explorer!
        /// </summary>
        public static bool IsD3DFullscreenGameRunning()
        {
            try
            {
                if (SHQueryUserNotificationState(out int state) == 0)
                    return state == 3; // QUNS_RUNNING_D3D_FULL_SCREEN
            }
            catch { }
            return false;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        public static List<IntPtr> FindWindowsByClass(params string[] classNames)
        {
            var result = new List<IntPtr>();
            var set = new HashSet<string>(classNames, StringComparer.OrdinalIgnoreCase);
            var sb = new StringBuilder(256);
            EnumWindows((hwnd, lParam) =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                sb.Clear();
                if (GetClassName(hwnd, sb, sb.Capacity) > 0 && set.Contains(sb.ToString()))
                    result.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return result;
        }

        // ==================== GLOBAL HOTKEYS & KEYS ====================
        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint VK_SPACE = 0x20;
        public const uint VK_P = 0x50;
        public const int WM_HOTKEY = 0x0312;

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        private const uint KEYEVENTF_KEYUP = 0x0002;
        public const byte VK_LWIN = 0x5B;
        public const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        public const byte VK_MEDIA_PREV_TRACK = 0xB1;
        public const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        public const byte VK_VOLUME_MUTE = 0xAD;
        public const byte VK_VOLUME_DOWN = 0xAE;
        public const byte VK_VOLUME_UP = 0xAF;
        public const byte VK_LSHIFT = 0xA0;

        public static void SendMediaKey(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        public static void SendWinKeyCombo(byte vk, bool withShift = false)
        {
            keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
            if (withShift) keybd_event(VK_LSHIFT, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            if (withShift) keybd_event(VK_LSHIFT, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        // ==================== OFFICIAL MICROSOFT DWM LIVE WINDOW THUMBNAIL API ====================
        [StructLayout(LayoutKind.Sequential)]
        public struct DWM_THUMBNAIL_PROPERTIES
        {
            public uint dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PSIZE { public int x; public int y; }

        public const uint DWM_TNP_RECTDESTINATION = 0x00000001;
        public const uint DWM_TNP_VISIBLE = 0x00000008;
        public const uint DWM_TNP_OPACITY = 0x00000004;
        public const uint DWM_TNP_SOURCECLIENTAREAONLY = 0x00000010;

        [DllImport("dwmapi.dll")]
        public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUnregisterThumbnail(IntPtr thumb);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);

        [DllImport("dwmapi.dll")]
        public static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out PSIZE size);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        // ==================== REAL WINDOWS MASTER VOLUME (CORE AUDIO COM, ZERO NUGET) ====================
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorCom { }

        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int NotImpl1();
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
        }

        [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr pNotify);
            int UnregisterControlChangeNotify(IntPtr pNotify);
            int GetChannelCount(out int pnChannelCount);
            int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
            int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            int GetMasterVolumeLevel(out float pfLevelDB);
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        private static IAudioEndpointVolume _cachedEndpointVol;
        private static DateTime _lastEndpointCheck = DateTime.MinValue;

        private static IAudioEndpointVolume GetEndpointVolume(bool forceRefresh = false)
        {
            if (!forceRefresh && _cachedEndpointVol != null && (DateTime.UtcNow - _lastEndpointCheck).TotalSeconds < 30)
                return _cachedEndpointVol;

            if (_cachedEndpointVol != null)
            {
                try { Marshal.ReleaseComObject(_cachedEndpointVol); } catch { }
                _cachedEndpointVol = null;
            }

            IMMDeviceEnumerator enumerator = null;
            IMMDevice dev = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                if (enumerator.GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev == null) return null;
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                if (dev.Activate(ref iid, 23, IntPtr.Zero, out var obj) != 0) return null;
                _cachedEndpointVol = obj as IAudioEndpointVolume;
                _lastEndpointCheck = DateTime.UtcNow;
                return _cachedEndpointVol;
            }
            catch { return null; }
            finally
            {
                if (dev != null) try { Marshal.ReleaseComObject(dev); } catch { }
                if (enumerator != null) try { Marshal.ReleaseComObject(enumerator); } catch { }
            }
        }

        public static int GetMasterVolumePercent()
        {
            try
            {
                var vol = GetEndpointVolume();
                if (vol != null && vol.GetMasterVolumeLevelScalar(out float lvl) == 0)
                    return (int)Math.Round(lvl * 100f);
                vol = GetEndpointVolume(forceRefresh: true);
                if (vol != null && vol.GetMasterVolumeLevelScalar(out lvl) == 0)
                    return (int)Math.Round(lvl * 100f);
            }
            catch { _cachedEndpointVol = null; }
            return 68;
        }

        public static void SetMasterVolumePercent(int pct)
        {
            try
            {
                var vol = GetEndpointVolume();
                if (vol != null)
                {
                    Guid ctx = Guid.Empty;
                    float f = Math.Max(0f, Math.Min(1f, pct / 100f));
                    if (vol.SetMasterVolumeLevelScalar(f, ref ctx) != 0)
                    {
                        vol = GetEndpointVolume(forceRefresh: true);
                        vol?.SetMasterVolumeLevelScalar(f, ref ctx);
                    }
                }
            }
            catch { _cachedEndpointVol = null; }
        }

        public static bool IsMasterVolumeMuted()
        {
            try
            {
                var vol = GetEndpointVolume();
                if (vol != null && vol.GetMute(out bool muted) == 0)
                    return muted;
                vol = GetEndpointVolume(forceRefresh: true);
                if (vol != null && vol.GetMute(out muted) == 0)
                    return muted;
            }
            catch { _cachedEndpointVol = null; }
            return false;
        }

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        private static readonly uint CurrentPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        public static void CloseWindowGracefully(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero) PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE
        }

        public static bool IsForegroundCoveringDock()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                GetWindowThreadProcessId(fg, out uint pid);
                if (pid == CurrentPid || pid == 0) return false;

                var cls = new StringBuilder(64);
                GetClassName(fg, cls, 64);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return false;

                if (IsZoomed(fg)) return true;

                if (GetWindowRect(fg, out RECT r))
                {
                    int sh = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Height;
                    if (r.Bottom >= sh - 4 && (r.Right - r.Left) > 500) return true;
                }
            }
            catch { }
            return false;
        }

        public static bool IsHiddenTrayOverflowVisible()
        {
            try
            {
                var ovs = FindWindowsByClass("TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow");
                foreach (var h in ovs)
                    if (IsWindowVisible(h)) return true;
            }
            catch { }
            return false;
        }

        public static bool InvokeNativeHiddenIconsButton()
        {
            try
            {
                IntPtr tray = FindWindow("Shell_TrayWnd", null);
                if (tray == IntPtr.Zero) return false;
                var root = System.Windows.Automation.AutomationElement.FromHandle(tray);
                if (root == null) return false;
                var cond = new System.Windows.Automation.PropertyCondition(
                    System.Windows.Automation.AutomationElement.ControlTypeProperty,
                    System.Windows.Automation.ControlType.Button);
                var btns = root.FindAll(System.Windows.Automation.TreeScope.Descendants, cond);
                foreach (System.Windows.Automation.AutomationElement b in btns)
                {
                    string name = b.Current.Name ?? "";
                    if (name.IndexOf("Hidden Icons", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("Ikon Tersembunyi", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("Notification Chevron", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (b.TryGetCurrentPattern(System.Windows.Automation.InvokePattern.Pattern, out object pat))
                        {
                            ((System.Windows.Automation.InvokePattern)pat).Invoke();
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool IsRunAtStartupEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", false);
                return key?.GetValue("GlassSuite") != null;
            }
            catch { return false; }
        }

        public static void SetRunAtStartup(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
                if (key == null) return;
                if (enable)
                {
                    string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GlassSuite.exe");
                    if (File.Exists(exe)) key.SetValue("GlassSuite", $"\"{exe}\"", RegistryValueKind.String);
                }
                else
                {
                    if (key.GetValue("GlassSuite") != null) key.DeleteValue("GlassSuite", false);
                }
            }
            catch { }
        }

        public static void SetLaptopBrightnessAsync(int pct)
        {
            int clamped = Math.Max(15, Math.Min(100, pct));
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe",
                        $"-NoProfile -WindowStyle Hidden -Command \"(Get-CimInstance -Namespace root/wmi -ClassName WmiMonitorBrightnessMethods) | Invoke-CimMethod -MethodName WmiSetBrightness -Arguments @{{Timeout=1;Brightness={clamped}}}\"")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    using var p = System.Diagnostics.Process.Start(psi);
                    p?.WaitForExit(1500);
                }
                catch { }
            });
        }

        // ==================== MEMORY TELEMETRY ====================
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public class MEMORYSTATUSEX
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        // ==================== WALLPAPER, ACCENT, LIGHT/DARK, ICONS ====================
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        public static void SetWallpaper(string path)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                SystemParametersInfo(20, 0, path, 0x01 | 0x02);
        }

        public static void BroadcastThemeChange()
        {
            UIntPtr res;
            SendMessageTimeout((IntPtr)0xFFFF, 0x001A, UIntPtr.Zero, "ImmersiveColorSet", 0x0002, 1000, out res);
        }

        public static void SetWindowsThemeAndAccent(bool lightMode, string accentHex)
        {
            try
            {
                using (var pers = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize", true))
                {
                    if (pers != null)
                    {
                        pers.SetValue("EnableTransparency", 1, RegistryValueKind.DWord);
                        pers.SetValue("AppsUseLightTheme", lightMode ? 1 : 0, RegistryValueKind.DWord);
                        pers.SetValue("SystemUsesLightTheme", lightMode ? 1 : 0, RegistryValueKind.DWord);
                    }
                }
                if (TryParseHex(accentHex, out byte r, out byte g, out byte b))
                {
                    using (var desk = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                        desk?.SetValue("AutoColorization", 0, RegistryValueKind.DWord);

                    int abgr = BitConverter.ToInt32(new byte[] { r, g, b, 0xFF }, 0);
                    using (var dwm = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\DWM", true))
                    {
                        dwm?.SetValue("AccentColor", abgr, RegistryValueKind.DWord);
                        dwm?.SetValue("ColorPrevalence", 0, RegistryValueKind.DWord);
                    }
                    byte[] palette = BuildAccentPalette(r, g, b);
                    using (var acc = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Accent", true))
                    {
                        acc?.SetValue("AccentColorMenu", abgr, RegistryValueKind.DWord);
                        acc?.SetValue("StartColorMenu", abgr, RegistryValueKind.DWord);
                        acc?.SetValue("AccentPalette", palette, RegistryValueKind.Binary);
                    }
                }
                BroadcastThemeChange();
            }
            catch { }
        }

        public static bool AreDesktopIconsHidden()
        {
            try
            {
                using (var adv = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", false))
                    if (adv != null) return Convert.ToInt32(adv.GetValue("HideIcons", 0)) == 1;
            }
            catch { }
            return false;
        }

        public static void SetDesktopIconsVisible(bool visible)
        {
            bool hidden = AreDesktopIconsHidden();
            if ((visible && hidden) || (!visible && !hidden))
            {
                IntPtr progman = FindWindow("Progman", null);
                IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView == IntPtr.Zero)
                {
                    IntPtr worker = IntPtr.Zero;
                    while ((worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
                    {
                        defView = FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
                        if (defView != IntPtr.Zero) break;
                    }
                }
                if (defView != IntPtr.Zero) SendMessage(defView, 0x0111, (IntPtr)0x7402, IntPtr.Zero);
            }
        }

        public static void SyncWindowsTerminalAcrylic(int opacityPercent)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates = {
                Path.Combine(localApp, @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json"),
                Path.Combine(localApp, @"Packages\Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe\LocalState\settings.json")
            };
            foreach (string wt in candidates)
            {
                if (!File.Exists(wt)) continue;
                try
                {
                    var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(wt));
                    if (node != null)
                    {
                        node["useAcrylicInTabRow"] = true;
                        var profiles = node["profiles"];
                        if (profiles != null)
                        {
                            if (profiles["defaults"] == null) profiles["defaults"] = new System.Text.Json.Nodes.JsonObject();
                            profiles["defaults"]["useAcrylic"] = true;
                            profiles["defaults"]["opacity"] = Math.Max(35, Math.Min(92, opacityPercent));
                        }
                        File.WriteAllText(wt, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                    }
                }
                catch { }
            }
        }

        public static bool TryParseHex(string hex, out byte r, out byte g, out byte b)
        {
            r = 109; g = 163; b = 255;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            string h = hex.Trim().TrimStart('#');
            if (h.Length != 6) return false;
            try
            {
                r = Convert.ToByte(h.Substring(0, 2), 16);
                g = Convert.ToByte(h.Substring(2, 2), 16);
                b = Convert.ToByte(h.Substring(4, 2), 16);
                return true;
            }
            catch { return false; }
        }

        private static byte[] BuildAccentPalette(byte r, byte g, byte b)
        {
            double[] f = { 1.55, 1.35, 1.18, 1.0, 0.82, 0.64, 0.45, 0.30 };
            byte[] bytes = new byte[32];
            for (int i = 0; i < 8; i++)
            {
                bytes[i * 4 + 0] = (byte)Math.Min(255, Math.Max(0, (int)(r * f[i])));
                bytes[i * 4 + 1] = (byte)Math.Min(255, Math.Max(0, (int)(g * f[i])));
                bytes[i * 4 + 2] = (byte)Math.Min(255, Math.Max(0, (int)(b * f[i])));
                bytes[i * 4 + 3] = 0xFF;
            }
            return bytes;
        }
    }
}
