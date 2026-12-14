using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
using System.Windows.Threading;

namespace GlassSuite
{
    /// <summary>
    /// Manages native Windows taskbar visibility (for our 3-mode self-built Glass Dock),
    /// official DWM Acrylic/Mica backdrop on File Explorer & Notepad,
    /// Auto Gaming / Low-Battery Mode, and Auto Day/Night scheduler.
    /// Zero DLL injection, zero third-party tools.
    /// </summary>
    public class SystemGlassService
    {
        private readonly DispatcherTimer _windowTimer;
        private readonly DispatcherTimer _smartTimer;
        private ThemeConfig _cfg;
        private bool _suspendedForGaming;
        private bool _lastAutoDayState;
        private bool _autoDayInit;

        public event Action<bool> GamingStateChanged;
        public event Action<bool> AutoDayNightTriggered;

        private static readonly HashSet<string> IgnoreFullscreen = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "SearchHost", "ShellExperienceHost", "StartMenuExperienceHost",
            "LockApp", "ApplicationFrameHost", "msedge", "chrome", "firefox", "Code", "GlassSuite"
        };

        public bool IsGamingSuspended => _suspendedForGaming;
        public bool PauseNativeTaskbarHide { get; set; }

        public SystemGlassService(ThemeConfig initialConfig)
        {
            _cfg = initialConfig;

            _windowTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) };
            _windowTimer.Tick += (s, e) =>
            {
                if (_suspendedForGaming) return;
                SyncNativeTaskbar();
                ApplyExplorerAndWindowGlass();
            };

            _smartTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _smartTimer.Tick += (s, e) => CheckSmartAutomation();
        }

        public void Start()
        {
            SyncNativeTaskbar();
            ApplyExplorerAndWindowGlass();
            _windowTimer.Start();
            _smartTimer.Start();
        }

        public void UpdateConfig(ThemeConfig cfg)
        {
            _cfg = cfg;
            if (!_suspendedForGaming)
            {
                SyncNativeTaskbar();
                ApplyExplorerAndWindowGlass();
            }
        }

        public void SyncNativeTaskbar()
        {
            if (PauseNativeTaskbarHide) return;
            bool useCustomDock = _cfg.TaskbarStyle == "floating-dock" ||
                                 _cfg.TaskbarStyle == "split-pills" ||
                                 _cfg.TaskbarStyle == "full-slim";

            if (useCustomDock)
            {
                NativeWin32.SetNativeTaskbarVisible(false);
            }
            else
            {
                NativeWin32.SetNativeTaskbarVisible(true);
                var bars = NativeWin32.FindWindowsByClass("Shell_TrayWnd", "Shell_SecondaryTrayWnd");
                foreach (IntPtr hwnd in bars)
                    NativeWin32.ApplyAcrylicBlur(hwnd, 0, 0, 0, 0, false);
            }
        }

        public void ApplyExplorerAndWindowGlass()
        {
            if (_cfg.ExplorerBackdrop == "default") return;
            int backdrop = _cfg.ExplorerBackdrop == "mica"
                ? NativeWin32.DWMSBT_TABBEDWINDOW
                : NativeWin32.DWMSBT_TRANSIENTWINDOW;

            uint? borderBgr = null;
            if (NativeWin32.TryParseHex(_cfg.AccentHex, out byte ar, out byte ag, out byte ab))
                borderBgr = ((uint)ab << 16) | ((uint)ag << 8) | ar;

            var windows = NativeWin32.FindWindowsByClass("CabinetWClass", "Notepad");
            foreach (IntPtr hwnd in windows)
            {
                NativeWin32.SetRoundedCornersAndBorder(hwnd, !_cfg.LightMode, borderBgr);
                NativeWin32.SetSystemBackdrop(hwnd, backdrop);
            }
        }

        public void RestoreTaskbarAndExplorer()
        {
            NativeWin32.SetNativeTaskbarVisible(true);
            var bars = NativeWin32.FindWindowsByClass("Shell_TrayWnd", "Shell_SecondaryTrayWnd");
            foreach (IntPtr hwnd in bars)
                NativeWin32.ApplyAcrylicBlur(hwnd, 0, 0, 0, 0, false);

            var windows = NativeWin32.FindWindowsByClass("CabinetWClass", "Notepad");
            foreach (IntPtr hwnd in windows)
                NativeWin32.SetSystemBackdrop(hwnd, NativeWin32.DWMSBT_AUTO);
        }

        private void CheckSmartAutomation()
        {
            if (_cfg.AutoGamingMode)
            {
                bool shouldSuspend = IsFullscreenGameActive();
                var pwr = SystemInformation.PowerStatus;
                if (pwr.PowerLineStatus == PowerLineStatus.Offline && pwr.BatteryLifePercent < 0.35f)
                    shouldSuspend = true;

                if (shouldSuspend != _suspendedForGaming)
                {
                    _suspendedForGaming = shouldSuspend;
                    if (_suspendedForGaming) RestoreTaskbarAndExplorer();
                    else { SyncNativeTaskbar(); ApplyExplorerAndWindowGlass(); }
                    GamingStateChanged?.Invoke(_suspendedForGaming);
                }
            }
            else if (_suspendedForGaming)
            {
                _suspendedForGaming = false;
                SyncNativeTaskbar();
                GamingStateChanged?.Invoke(false);
            }

            if (_cfg.AutoDayNight)
            {
                int hour = DateTime.Now.Hour;
                bool isDay = hour >= 7 && hour < 18;
                if (!_autoDayInit || isDay != _lastAutoDayState)
                {
                    _autoDayInit = true;
                    _lastAutoDayState = isDay;
                    if (_cfg.LightMode != isDay) AutoDayNightTriggered?.Invoke(isDay);
                }
            }
        }

        private bool IsFullscreenGameActive()
        {
            return NativeWin32.IsD3DFullscreenGameRunning();
        }

        public void Stop()
        {
            _windowTimer.Stop();
            _smartTimer.Stop();
            RestoreTaskbarAndExplorer();
        }
    }
}
