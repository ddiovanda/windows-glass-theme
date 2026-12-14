using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GlassSuite
{
    public class DockAppEntry
    {
        public string Key { get; set; }
        public string Name { get; set; }
        public string LnkPath { get; set; }
        public string ExeName { get; set; }
        public IntPtr Hwnd { get; set; }
        public bool IsRunning => Hwnd != IntPtr.Zero;
        public bool IsActive { get; set; }
        public bool IsPinned { get; set; }
        public ImageSource Icon { get; set; }
    }

    /// <summary>
    /// 100% pure offline Win32 Taskbar Synchronizer.
    /// Reads real Windows Pinned Taskbar shortcuts AND live running desktop windows with their native icons.
    /// </summary>
    public static class TaskbarSync
    {
        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hwnd, uint uCmd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hwnd, StringBuilder sb, int maxCount);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

        [DllImport("user32.dll", EntryPoint = "GetClassLongPtr")]
        private static extern IntPtr GetClassLongPtr64(IntPtr hwnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, out SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_APPWINDOW = 0x00040000;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const uint GW_OWNER = 4;
        private const int DWMWA_CLOAKED = 14;
        private const uint WM_GETICON = 0x007F;
        private const int GCLP_HICON = -14;
        private const int GCLP_HICONSM = -34;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;
        private const int SW_RESTORE = 9;
        private const int SW_MINIMIZE = 6;
        private const int SW_SHOW = 5;

        private static readonly uint MyPid = (uint)Process.GetCurrentProcess().Id;
        private static readonly Dictionary<string, ImageSource> IconCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> LnkTargetCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static IntPtr _lastExternalForeground = IntPtr.Zero;

        public static void TrackForegroundWindow()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            GetWindowThreadProcessId(fg, out uint pid);
            if (pid != 0 && pid != MyPid)
                _lastExternalForeground = fg;
        }

        private static List<(string Name, string LnkPath, string TargetPath, string ExeName)> _cachedPins;
        private static DateTime _lastPinScan = DateTime.MinValue;

        private static List<(string Name, string LnkPath, string TargetPath, string ExeName)> LoadPinnedApps()
        {
            if (_cachedPins != null && (DateTime.Now - _lastPinScan).TotalSeconds < 20)
                return _cachedPins;

            var list = new List<(string, string, string, string)>();
            try
            {
                string pinDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

                if (Directory.Exists(pinDir))
                {
                    foreach (var lnk in Directory.EnumerateFiles(pinDir, "*.lnk").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    {
                        string name = Path.GetFileNameWithoutExtension(lnk);
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        if (name.Equals("File Explorer", StringComparison.OrdinalIgnoreCase)) continue; // Avoid duplicating Glass Folder icon
                        string target = ResolveLnkTarget(lnk);
                        string exe = !string.IsNullOrEmpty(target) ? Path.GetFileNameWithoutExtension(target) : name;
                        list.Add((name, lnk, target, exe));
                    }
                }
            }
            catch { }

            _cachedPins = list;
            _lastPinScan = DateTime.Now;
            return list;
        }

        private static string ResolveLnkTarget(string lnkPath)
        {
            if (LnkTargetCache.TryGetValue(lnkPath, out string cached)) return cached;
            string target = "";
            try
            {
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType != null)
                {
                    dynamic shell = Activator.CreateInstance(shellType);
                    dynamic sc = shell.CreateShortcut(lnkPath);
                    target = sc.TargetPath as string ?? "";
                    Marshal.ReleaseComObject(sc);
                    Marshal.ReleaseComObject(shell);
                }
            }
            catch { }
            LnkTargetCache[lnkPath] = target;
            return target;
        }

        public static List<DockAppEntry> GetDockApps(int maxItems = 14)
        {
            var result = new List<DockAppEntry>();
            var byExe = new Dictionary<string, DockAppEntry>(StringComparer.OrdinalIgnoreCase);

            // 1. Add user's real Windows Pinned Taskbar apps first (use target .exe icon so NO ugly shortcut arrow overlay!)
            foreach (var pin in LoadPinnedApps())
            {
                string iconPath = !string.IsNullOrEmpty(pin.TargetPath) && File.Exists(pin.TargetPath) ? pin.TargetPath : pin.LnkPath;
                var entry = new DockAppEntry
                {
                    Key = "pin:" + pin.Name,
                    Name = pin.Name,
                    LnkPath = pin.LnkPath,
                    ExeName = pin.ExeName,
                    IsPinned = true,
                    Icon = GetIconForPath(iconPath)
                };
                result.Add(entry);
                if (!string.IsNullOrEmpty(pin.ExeName) && !byExe.ContainsKey(pin.ExeName))
                    byExe[pin.ExeName] = entry;
            }

            // 2. Enumerate live running desktop windows
            IntPtr fg = GetForegroundWindow();
            var seenRunningExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            EnumWindows((hwnd, lParam) =>
            {
                if (!IsWindowVisible(hwnd)) return true;

                int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                if ((ex & WS_EX_TOOLWINDOW) != 0) return true;
                if ((ex & WS_EX_NOACTIVATE) != 0 && (ex & WS_EX_APPWINDOW) == 0) return true;

                IntPtr owner = GetWindow(hwnd, GW_OWNER);
                if (owner != IntPtr.Zero && (ex & WS_EX_APPWINDOW) == 0) return true;

                if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                    return true;

                int len = GetWindowTextLength(hwnd);
                if (len <= 0) return true;

                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == MyPid || pid == 0) return true;

                var sb = new StringBuilder(Math.Min(128, len + 1));
                GetWindowText(hwnd, sb, sb.Capacity);
                string title = sb.ToString().Trim();
                if (string.IsNullOrEmpty(title) || title == "Program Manager" || title == "Windows Input Experience")
                    return true;

                string procName = "";
                string exePath = "";
                try
                {
                    using var proc = Process.GetProcessById((int)pid);
                    procName = proc.ProcessName;
                    try { exePath = proc.MainModule?.FileName ?? ""; } catch { }
                }
                catch { return true; }

                if (procName.Equals("TextInputHost", StringComparison.OrdinalIgnoreCase)
                    || procName.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) && title == "Settings"
                    || procName.Equals("ShellExperienceHost", StringComparison.OrdinalIgnoreCase)
                    || procName.Equals("SearchHost", StringComparison.OrdinalIgnoreCase)
                    || procName.Equals("StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase))
                    return true;

                bool isActive = hwnd == fg;

                // Match against pinned app first
                if (!string.IsNullOrEmpty(procName) && byExe.TryGetValue(procName, out var pinned))
                {
                    if (pinned.Hwnd == IntPtr.Zero || isActive)
                    {
                        pinned.Hwnd = hwnd;
                        pinned.Name = title;
                    }
                    if (isActive) pinned.IsActive = true;
                    return true;
                }

                // Group multiple windows of same process cleanly (like Windows 11 Taskbar grouping)
                string groupKey = !string.IsNullOrEmpty(procName) ? procName : hwnd.ToString();
                if (!seenRunningExes.Add(groupKey))
                {
                    var existing = result.FirstOrDefault(r => !r.IsPinned && r.ExeName.Equals(groupKey, StringComparison.OrdinalIgnoreCase));
                    if (existing != null && isActive)
                    {
                        existing.Hwnd = hwnd;
                        existing.Name = title;
                        existing.IsActive = true;
                    }
                    return true;
                }

                var icon = GetWindowIcon(hwnd, exePath);
                result.Add(new DockAppEntry
                {
                    Key = "run:" + groupKey,
                    Name = title,
                    ExeName = groupKey,
                    Hwnd = hwnd,
                    IsActive = isActive,
                    IsPinned = false,
                    Icon = icon
                });
                return true;
            }, IntPtr.Zero);

            // Keep pinned apps + active/running apps within maxItems cleanly
            if (result.Count > maxItems)
            {
                var running = result.Where(r => r.IsRunning).ToList();
                var idlePins = result.Where(r => !r.IsRunning).Take(Math.Max(0, maxItems - running.Count)).ToList();
                result = result.Where(r => running.Contains(r) || idlePins.Contains(r)).Take(maxItems).ToList();
            }

            return result;
        }

        public static void ActivateOrLaunch(DockAppEntry app)
        {
            if (app == null) return;
            if (app.Hwnd != IntPtr.Zero)
            {
                try
                {
                    IntPtr fg = GetForegroundWindow();
                    GetWindowThreadProcessId(fg, out uint fgPid);
                    IntPtr effectiveFg = (fgPid == MyPid) ? _lastExternalForeground : fg;

                    if (IsIconic(app.Hwnd))
                    {
                        ShowWindow(app.Hwnd, SW_RESTORE);
                        SetForegroundWindow(app.Hwnd);
                        _lastExternalForeground = app.Hwnd;
                    }
                    else if (effectiveFg == app.Hwnd)
                    {
                        // 2nd click on the currently active app -> MINIMIZE just like native Windows 11 Taskbar!
                        ShowWindow(app.Hwnd, SW_MINIMIZE);
                        if (_lastExternalForeground == app.Hwnd) _lastExternalForeground = IntPtr.Zero;
                    }
                    else
                    {
                        ShowWindow(app.Hwnd, SW_SHOW);
                        SetForegroundWindow(app.Hwnd);
                        _lastExternalForeground = app.Hwnd;
                    }
                }
                catch { }
            }
            else if (!string.IsNullOrEmpty(app.LnkPath) && File.Exists(app.LnkPath))
            {
                try { Process.Start(new ProcessStartInfo(app.LnkPath) { UseShellExecute = true }); } catch { }
            }
        }

        public static string GetExePath(DockAppEntry app)
        {
            if (app == null) return "";
            try
            {
                if (!string.IsNullOrEmpty(app.LnkPath) && File.Exists(app.LnkPath))
                {
                    string target = ResolveLnkTarget(app.LnkPath);
                    if (!string.IsNullOrEmpty(target) && File.Exists(target)) return target;
                }
                if (app.Hwnd != IntPtr.Zero)
                {
                    GetWindowThreadProcessId(app.Hwnd, out uint pid);
                    if (pid != 0)
                    {
                        using var proc = Process.GetProcessById((int)pid);
                        string exe = proc.MainModule?.FileName;
                        if (!string.IsNullOrEmpty(exe) && File.Exists(exe)) return exe;
                    }
                }
            }
            catch { }
            return "";
        }

        public static int GetProcessId(DockAppEntry app)
        {
            if (app == null || app.Hwnd == IntPtr.Zero) return 0;
            GetWindowThreadProcessId(app.Hwnd, out uint pid);
            return (int)pid;
        }

        public static void LaunchAsAdmin(DockAppEntry app)
        {
            string target = GetExePath(app);
            if (string.IsNullOrEmpty(target)) target = app?.LnkPath;
            if (string.IsNullOrEmpty(target)) return;
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, Verb = "runas" }); } catch { }
        }

        public static void TogglePinToTaskbar(DockAppEntry app)
        {
            if (app == null) return;
            string pinDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            try
            {
                if (app.IsPinned && !string.IsNullOrEmpty(app.LnkPath) && File.Exists(app.LnkPath))
                {
                    File.Delete(app.LnkPath);
                    _cachedPins = null;
                }
                else
                {
                    string exe = GetExePath(app);
                    if (!string.IsNullOrEmpty(exe) && File.Exists(exe) && Directory.Exists(pinDir))
                    {
                        string safeName = string.Join("_", (app.ExeName ?? Path.GetFileNameWithoutExtension(exe)).Split(Path.GetInvalidFileNameChars()));
                        string lnk = Path.Combine(pinDir, safeName + ".lnk");
                        var shellType = Type.GetTypeFromProgID("WScript.Shell");
                        if (shellType != null)
                        {
                            dynamic shell = Activator.CreateInstance(shellType);
                            dynamic sc = shell.CreateShortcut(lnk);
                            sc.TargetPath = exe;
                            sc.WorkingDirectory = Path.GetDirectoryName(exe);
                            sc.Save();
                            Marshal.ReleaseComObject(sc);
                            Marshal.ReleaseComObject(shell);
                        }
                        _cachedPins = null;
                    }
                }
            }
            catch { }
        }

        public static void LaunchNewInstance(DockAppEntry app)
        {
            if (app == null) return;
            try
            {
                if (!string.IsNullOrEmpty(app.LnkPath) && File.Exists(app.LnkPath))
                {
                    Process.Start(new ProcessStartInfo(app.LnkPath) { UseShellExecute = true });
                    return;
                }
                if (app.Hwnd != IntPtr.Zero)
                {
                    GetWindowThreadProcessId(app.Hwnd, out uint pid);
                    if (pid != 0)
                    {
                        using var proc = Process.GetProcessById((int)pid);
                        string exe = proc.MainModule?.FileName;
                        if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                    }
                }
            }
            catch { }
        }

        public static ImageSource GetIconForPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (IconCache.TryGetValue(path, out var cached)) return cached;

            try
            {
                SHGetFileInfo(path, 0, out SHFILEINFO shfi, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), SHGFI_ICON | SHGFI_LARGEICON);
                if (shfi.hIcon != IntPtr.Zero)
                {
                    try
                    {
                        var bs = Imaging.CreateBitmapSourceFromHIcon(shfi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(24, 24));
                        bs.Freeze();
                        IconCache[path] = bs;
                        return bs;
                    }
                    finally { DestroyIcon(shfi.hIcon); }
                }
            }
            catch { }
            return null;
        }

        private static ImageSource GetWindowIcon(IntPtr hwnd, string exePath)
        {
            if (!string.IsNullOrEmpty(exePath) && IconCache.TryGetValue(exePath, out var cached))
                return cached;

            IntPtr hIcon = IntPtr.Zero;
            SendMessageTimeout(hwnd, WM_GETICON, (IntPtr)1, IntPtr.Zero, SMTO_ABORTIFHUNG, 80, out hIcon);
            if (hIcon == IntPtr.Zero)
                SendMessageTimeout(hwnd, WM_GETICON, (IntPtr)2, IntPtr.Zero, SMTO_ABORTIFHUNG, 80, out hIcon);
            if (hIcon == IntPtr.Zero)
                hIcon = GetClassLongPtr64(hwnd, GCLP_HICON);
            if (hIcon == IntPtr.Zero)
                hIcon = GetClassLongPtr64(hwnd, GCLP_HICONSM);

            if (hIcon != IntPtr.Zero)
            {
                try
                {
                    var bs = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(24, 24));
                    bs.Freeze();
                    if (!string.IsNullOrEmpty(exePath)) IconCache[exePath] = bs;
                    return bs;
                }
                catch { }
            }

            if (!string.IsNullOrEmpty(exePath))
                return GetIconForPath(exePath);

            return null;
        }
    }
}
