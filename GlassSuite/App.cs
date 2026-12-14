using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using Application = System.Windows.Application;

namespace GlassSuite
{
    public class GlassApplication : Application
    {
        private static Mutex _singleInstanceMutex;
        private ThemeConfig _cfg;
        private SystemGlassService _glassService;
        private MediaSessionService _mediaService;
        private TopStatusPillWindow _topPill;
        private PresentationExitPill _presExitPill;
        private GlassToastWindow _toast;
        private GlassHudWindow _hud;
        private GlassContextMenuWindow _ctxMenu;
        private ClockWidget _clockWidget;
        private TelemetryWidget _teleWidget;
        private MediaWidget _mediaWidget;
        private QuickNotesWidget _notesWidget;
        private GlassExplorerWindow _glassExplorer;
        private GlassTerminalWindow _glassTerminal;
        private DockManager _dockManager;
        private LauncherWindow _launcher;
        private StudioWindow _studio;
        private NotifyIcon _trayIcon;
        private Window _hotkeyHost;
        private bool _presentationMode;
        private bool _iconsBeforePresentation;
        private int _wpCycleIdx = 0;

        private const int HOTKEY_LAUNCHER = 9001;
        private const int HOTKEY_PRESENTATION = 9002;

        [STAThread]
        public static void Main(string[] args)
        {
            _singleInstanceMutex = new Mutex(true, "Local\\DiovaGlassSuiteSingleInstance", out bool createdNew);
            if (!createdNew) return;

            var app = new GlassApplication();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Run();
            _singleInstanceMutex.ReleaseMutex();
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ConfigStore.EnsureBackupSaved();
            _cfg = ConfigStore.LoadConfig();
            GlassUI.UpdateThemeResources(_cfg);
            OpticalBackdrop.PrepareWallpaper(_cfg.WallpaperPath, _cfg.BlurAmount);

            _glassService = new SystemGlassService(_cfg);
            _glassService.GamingStateChanged += OnGamingModeChanged;
            _glassService.AutoDayNightTriggered += OnAutoDayNight;

            // Overlays (1:1 HTML v2 + Glass HUD)
            _toast = new GlassToastWindow(_cfg);
            _hud = new GlassHudWindow(_cfg);
            _presExitPill = new PresentationExitPill(_cfg, TogglePresentationMode);
            _topPill = new TopStatusPillWindow(_cfg, () => _launcher.OpenCentered(), ToggleDayNight, ShowStudio);
            _ctxMenu = new GlassContextMenuWindow(
                _cfg,
                () => _launcher.OpenCentered(),
                ToggleGlassExplorer,
                ToggleGlassTerminal,
                CycleWallpaper,
                TogglePresentationMode,
                ShowStudio);

            // 4 Optical Glass Desktop Widgets
            _clockWidget = new ClockWidget(_cfg);
            _teleWidget = new TelemetryWidget(_cfg);
            _mediaWidget = new MediaWidget(_cfg);
            _notesWidget = new QuickNotesWidget(_cfg);

            _clockWidget.PositionChanged += (x, y) => { _cfg.ClockX = x; _cfg.ClockY = y; ConfigStore.SaveConfig(_cfg); };
            _teleWidget.PositionChanged += (x, y) => { _cfg.TeleX = x; _cfg.TeleY = y; ConfigStore.SaveConfig(_cfg); };
            _mediaWidget.PositionChanged += (x, y) => { _cfg.MediaX = x; _cfg.MediaY = y; ConfigStore.SaveConfig(_cfg); };
            _notesWidget.PositionChanged += (x, y) => { _cfg.NotesX = x; _cfg.NotesY = y; ConfigStore.SaveConfig(_cfg); };

            Action openCtx = () => _ctxMenu.OpenAtCursor(_cfg);
            _clockWidget.RightClicked += openCtx;
            _teleWidget.RightClicked += openCtx;
            _mediaWidget.RightClicked += openCtx;
            _notesWidget.RightClicked += openCtx;

            // 1:1 Optical-Glass File Explorer & PowerShell Terminal
            _glassExplorer = new GlassExplorerWindow(_cfg);
            _glassTerminal = new GlassTerminalWindow(_cfg);
            _glassExplorer.VisibilityToggled += SyncDockIndicators;
            _glassTerminal.VisibilityToggled += SyncDockIndicators;

            _launcher = new LauncherWindow(_cfg, HandleLauncherCommand);
            _dockManager = new DockManager(
                _cfg,
                () => _launcher.ToggleCentered(),
                ToggleGlassExplorer,
                ToggleGlassTerminal,
                ToggleStudio,
                () => { _glassExplorer.Hide(); SyncDockIndicators(); },
                () => { _glassTerminal.Hide(); SyncDockIndicators(); },
                () => { _studio.Hide(); SyncDockIndicators(); },
                TogglePresentationMode,
                ToggleDayNight,
                ToggleDesktopIcons,
                ToggleGlassBlur,
                ToggleAutoGaming,
                openCtx);

            _studio = new StudioWindow(
                _cfg,
                ApplyFullConfig,
                TogglePresentationMode,
                ToggleDesktopIcons,
                ResetToOriginalWindows,
                () => _launcher.OpenCentered(),
                ToggleGlassExplorer,
                ToggleGlassTerminal,
                ResetWidgetPositions);
            _studio.IsVisibleChanged += (s, ev) => SyncDockIndicators();

            AppDomain.CurrentDomain.ProcessExit += (s, ev) => { NativeWin32.SetNativeTaskbarVisible(true); _mediaService?.Dispose(); };
            DispatcherUnhandledException += (s, ev) =>
            {
                try { File.AppendAllText(Path.Combine(ConfigStore.BaseDir, "error.log"), $"[{DateTime.Now:o}] {ev.Exception}\r\n"); } catch { }
                ev.Handled = true;
            };

            SetupTrayIcon();
            RegisterGlobalHotkeys();

            ApplyFullConfig(_cfg, applyWallpaperAndSystem: true);
            _glassService.Start();

            // Start 100% offline Windows SMTC live media bridge (Title, Artist, Album Art, Play/Pause)
            _mediaService = new MediaSessionService();
            _mediaService.MediaUpdated += st => _mediaWidget.UpdateLiveMedia(st);
            _mediaService.Start();

            // Open Studio on first view so desktop matches HTML v2 1:1!
            _studio.Show();
            GlassUI.AnimatePopupIn(_studio, 10);
            SyncDockIndicators();
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new NotifyIcon { Text = "Glass Suite (100% Offline)", Icon = CreateGlassIcon(), Visible = true };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open Glass Theme Studio", null, (s, e) => ShowStudio());
            menu.Items.Add("Glass File Explorer", null, (s, e) => ToggleGlassExplorer());
            menu.Items.Add("Glass Terminal", null, (s, e) => ToggleGlassTerminal());
            menu.Items.Add("Glass Launcher (Ctrl+Space)", null, (s, e) => _launcher.OpenCentered());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Preset: Liquid Glass (Dark)", null, (s, e) => ApplyPresetById("liquid"));
            menu.Items.Add("Preset: Frosted Mist (Light)", null, (s, e) => ApplyPresetById("frosted"));
            menu.Items.Add("Preset: Obsidian Mica (Coding)", null, (s, e) => ApplyPresetById("mica"));
            menu.Items.Add("Preset: Clear Prism (Aurora)", null, (s, e) => ApplyPresetById("aurora"));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Toggle Presentation Mode (Ctrl+Shift+P)", null, (s, e) => TogglePresentationMode());
            menu.Items.Add("Reset ke Windows Standar", null, (s, e) => ResetToOriginalWindows());
            menu.Items.Add("Exit Glass Suite", null, (s, e) => ShutdownCleanly());
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += (s, e) => ShowStudio();
        }

        private Icon CreateGlassIcon()
        {
            using var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var bg = new SolidBrush(Color.FromArgb(230, 22, 32, 52));
                using var rim = new Pen(Color.FromArgb(220, 109, 163, 255), 2.5f);
                g.FillEllipse(bg, 2, 2, 28, 28);
                g.DrawEllipse(rim, 2, 2, 28, 28);
                using var f = new Font("Segoe UI", 14, System.Drawing.FontStyle.Bold);
                using var fg = new SolidBrush(Color.FromArgb(255, 160, 205, 255));
                g.DrawString("✦", f, fg, 5, 4);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }

        private void RegisterGlobalHotkeys()
        {
            _hotkeyHost = new Window { Width = 0, Height = 0, WindowStyle = WindowStyle.None, ShowInTaskbar = false, Opacity = 0 };
            _hotkeyHost.Show();
            _hotkeyHost.Hide();

            IntPtr hwnd = new WindowInteropHelper(_hotkeyHost).Handle;
            var src = HwndSource.FromHwnd(hwnd);
            src?.AddHook((IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                if (msg == NativeWin32.WM_HOTKEY)
                {
                    int id = wParam.ToInt32();
                    if (id == HOTKEY_LAUNCHER)
                    {
                        _launcher.ToggleCentered();
                        handled = true;
                    }
                    else if (id == HOTKEY_PRESENTATION)
                    {
                        TogglePresentationMode();
                        handled = true;
                    }
                }
                return IntPtr.Zero;
            });

            NativeWin32.RegisterHotKey(hwnd, HOTKEY_LAUNCHER, NativeWin32.MOD_CONTROL | NativeWin32.MOD_NOREPEAT, NativeWin32.VK_SPACE);
            NativeWin32.RegisterHotKey(hwnd, HOTKEY_PRESENTATION, NativeWin32.MOD_CONTROL | NativeWin32.MOD_SHIFT | NativeWin32.MOD_NOREPEAT, NativeWin32.VK_P);
        }

        private void ApplyPresetById(string id)
        {
            if (!ConfigStore.Presets.TryGetValue(id, out var p)) return;
            _cfg.PresetId = p.PresetId;
            _cfg.PresetName = p.PresetName;
            _cfg.LightMode = p.LightMode;
            _cfg.Opacity = p.Opacity;
            _cfg.AccentHex = p.AccentHex;
            _cfg.TaskbarStyle = p.TaskbarStyle;
            _cfg.ExplorerBackdrop = p.ExplorerBackdrop;
            if (File.Exists(p.WallpaperPath)) _cfg.WallpaperPath = p.WallpaperPath;
            _studio.SyncControlsFromConfig();
            ApplyFullConfig(_cfg, true);
            _toast.ShowToast($"Preset aktif: {_cfg.PresetName}", _cfg);
        }

        private void ApplyFullConfig(ThemeConfig cfg, bool applyWallpaperAndSystem)
        {
            _cfg = cfg;
            ConfigStore.SaveConfig(_cfg);
            GlassUI.UpdateThemeResources(_cfg);
            OpticalBackdrop.PrepareWallpaper(_cfg.WallpaperPath, _cfg.BlurAmount);

            if (applyWallpaperAndSystem)
            {
                if (!string.IsNullOrEmpty(_cfg.WallpaperPath) && File.Exists(_cfg.WallpaperPath))
                    NativeWin32.SetWallpaper(_cfg.WallpaperPath);
                NativeWin32.SetWindowsThemeAndAccent(_cfg.LightMode, _cfg.AccentHex);
                if (_cfg.SyncTerminal)
                    NativeWin32.SyncWindowsTerminalAcrylic(Math.Min(92, _cfg.Opacity + 15));
            }

            _glassService.UpdateConfig(_cfg);
            _hud?.UpdateConfig(_cfg);
            _topPill.ApplyTheme(_cfg);
            _launcher.ApplyTheme(_cfg);
            _studio.ApplyTheme(_cfg);
            _glassExplorer.ApplyTheme(_cfg);
            _glassTerminal.ApplyTheme(_cfg);
            _dockManager.ApplyAndSync(_cfg, _glassService.IsGamingSuspended);

            SyncWidgetVisibility();
            _clockWidget.ApplyTheme(_cfg);
            _teleWidget.ApplyTheme(_cfg);
            _mediaWidget.ApplyTheme(_cfg);
            _notesWidget.ApplyTheme(_cfg);
        }

        private void SyncWidgetVisibility()
        {
            bool hideAll = _presentationMode || _glassService.IsGamingSuspended;
            SetWinVisible(_topPill, !hideAll && _cfg.ShowTopPill);
            SetWinVisible(_clockWidget, !hideAll && _cfg.ShowClock);
            SetWinVisible(_teleWidget, !hideAll && _cfg.ShowTelemetry);
            SetWinVisible(_mediaWidget, !hideAll && _cfg.ShowMedia);
            SetWinVisible(_notesWidget, !hideAll && _cfg.ShowNotes);
            _dockManager.ApplyAndSync(_cfg, _glassService.IsGamingSuspended);

            if (_presentationMode) _presExitPill.ShowTop(_cfg);
            else _presExitPill.Hide();
        }

        private void SyncDockIndicators()
        {
            _dockManager?.SetAppIndicators(_glassExplorer.IsVisible, _glassTerminal.IsVisible, _studio.IsVisible);
        }

        private static void SetWinVisible(Window w, bool show)
        {
            if (show) { if (!w.IsVisible) w.Show(); }
            else { if (w.IsVisible) w.Hide(); }
        }

        private void ToggleGlassExplorer()
        {
            if (_glassExplorer.IsVisible && _glassExplorer.IsActive) _glassExplorer.Hide();
            else if (_glassExplorer.IsVisible) _glassExplorer.Activate();
            else { _glassExplorer.Show(); _glassExplorer.ApplyTheme(_cfg); GlassUI.AnimatePopupIn(_glassExplorer, 10); _glassExplorer.Activate(); }
            SyncDockIndicators();
        }

        private void ToggleGlassTerminal()
        {
            if (_glassTerminal.IsVisible && _glassTerminal.IsActive) _glassTerminal.Hide();
            else if (_glassTerminal.IsVisible) _glassTerminal.Activate();
            else { _glassTerminal.Show(); _glassTerminal.ApplyTheme(_cfg); GlassUI.AnimatePopupIn(_glassTerminal, 10); _glassTerminal.Activate(); }
            SyncDockIndicators();
        }

        private void ToggleStudio()
        {
            if (_studio.IsVisible && _studio.IsActive) _studio.Hide();
            else if (_studio.IsVisible) _studio.Activate();
            else ShowStudio();
            SyncDockIndicators();
        }

        private void ShowStudio()
        {
            _studio.Show();
            _studio.ApplyTheme(_cfg);
            GlassUI.AnimatePopupIn(_studio, 10);
            _studio.Activate();
            SyncDockIndicators();
        }

        private void ToggleDayNight() => ApplyPresetById(_cfg.LightMode ? "liquid" : "frosted");

        private void ToggleGlassBlur()
        {
            _cfg.GlassBlurEnabled = !_cfg.GlassBlurEnabled;
            ApplyFullConfig(_cfg, false);
            _toast.ShowToast(_cfg.GlassBlurEnabled ? "Optical Glass Blur ON" : "Glass Blur OFF (Perbandingan)", _cfg);
        }

        private void ToggleAutoGaming()
        {
            _cfg.AutoGamingMode = !_cfg.AutoGamingMode;
            ApplyFullConfig(_cfg, false);
            _toast.ShowToast(_cfg.AutoGamingMode ? "Auto Gaming Mode ON" : "Auto Gaming Mode OFF", _cfg);
        }

        private void CycleWallpaper()
        {
            var list = new[] {
                ("midnight-silk.png", "#6DA3FF", "Midnight Silk"),
                ("nordic-aurora.png", "#38D9A9", "Nordic Aurora"),
                ("alabaster-pearl.png", "#3F61A8", "Alabaster Pearl"),
                ("velvet-dusk.png", "#C084FC", "Velvet Dusk"),
                ("graphite-minimal.png", "#94A3B8", "Graphite Minimal")
            };
            _wpCycleIdx = (_wpCycleIdx + 1) % list.Length;
            var pick = list[_wpCycleIdx];
            _cfg.WallpaperPath = Path.Combine(ConfigStore.WallpaperDir, pick.Item1);
            if (_cfg.AutoTint) _cfg.AccentHex = pick.Item2;
            ApplyFullConfig(_cfg, true);
            _toast.ShowToast($"Wallpaper: {pick.Item3} (Auto-Tint {_cfg.AccentHex})", _cfg);
        }

        private void TogglePresentationMode()
        {
            _presentationMode = !_presentationMode;
            if (_presentationMode)
            {
                _iconsBeforePresentation = !NativeWin32.AreDesktopIconsHidden();
                NativeWin32.SetDesktopIconsVisible(false);
                _studio.Hide();
                _toast.ShowToast("Presentation Mode ON — Desktop Bersih", _cfg);
            }
            else
            {
                if (_iconsBeforePresentation) NativeWin32.SetDesktopIconsVisible(true);
                _toast.ShowToast("Presentation Mode OFF", _cfg);
            }
            SyncWidgetVisibility();
        }

        private void ResetWidgetPositions()
        {
            _cfg.ClockX = 40; _cfg.ClockY = 36;
            _cfg.TeleX = 40; _cfg.TeleY = 172;
            _cfg.MediaX = 40; _cfg.MediaY = 360;
            _cfg.NotesX = 40; _cfg.NotesY = 488;
            _clockWidget.MoveToCardPos(_cfg.ClockX, _cfg.ClockY);
            _teleWidget.MoveToCardPos(_cfg.TeleX, _cfg.TeleY);
            _mediaWidget.MoveToCardPos(_cfg.MediaX, _cfg.MediaY);
            _notesWidget.MoveToCardPos(_cfg.NotesX, _cfg.NotesY);
            ConfigStore.SaveConfig(_cfg);
            _toast.ShowToast("Posisi widget dikembalikan ke default", _cfg);
        }

        private void ToggleDesktopIcons()
        {
            bool hidden = NativeWin32.AreDesktopIconsHidden();
            NativeWin32.SetDesktopIconsVisible(hidden);
            _toast.ShowToast(hidden ? "Ikon desktop ditampilkan" : "Ikon desktop disembunyikan", _cfg);
        }

        private void OnGamingModeChanged(bool gamingActive) => Dispatcher.Invoke(SyncWidgetVisibility);
        private void OnAutoDayNight(bool isDay) => Dispatcher.Invoke(() => ApplyPresetById(isDay ? "frosted" : "liquid"));

        private void HandleLauncherCommand(string cmd)
        {
            if (cmd == "studio") ShowStudio();
            else if (cmd == "explorer") ToggleGlassExplorer();
            else if (cmd == "terminal") ToggleGlassTerminal();
            else if (cmd == "presentation") TogglePresentationMode();
            else if (cmd == "icons") ToggleDesktopIcons();
            else if (cmd == "reset") ResetToOriginalWindows();
            else if (cmd.StartsWith("preset:")) ApplyPresetById(cmd.Substring(7));
        }

        private void ResetToOriginalWindows()
        {
            _dockManager.HideAll();
            _glassExplorer.Hide();
            _glassTerminal.Hide();
            _presExitPill.Hide();
            _glassService.RestoreTaskbarAndExplorer();
            NativeWin32.SetRunAtStartup(false);
            ConfigStore.RestoreOriginalWindows();
            _presentationMode = false;
            _cfg.ShowTopPill = false; _cfg.ShowClock = false; _cfg.ShowTelemetry = false; _cfg.ShowMedia = false; _cfg.ShowNotes = false;
            _cfg.TaskbarStyle = "native"; _cfg.ExplorerBackdrop = "default";
            _studio.SyncControlsFromConfig();
            SyncWidgetVisibility();
            _toast.ShowToast("Windows dikembalikan ke kondisi awal!", _cfg);
        }

        private void ShutdownCleanly()
        {
            try
            {
                _dockManager.Dispose();
                _glassService.Stop();
                _mediaService?.Dispose();
                IntPtr hwnd = new WindowInteropHelper(_hotkeyHost).Handle;
                NativeWin32.UnregisterHotKey(hwnd, HOTKEY_LAUNCHER);
                NativeWin32.UnregisterHotKey(hwnd, HOTKEY_PRESENTATION);
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            catch { }
            Shutdown();
        }
    }
}
