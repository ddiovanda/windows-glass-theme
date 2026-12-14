using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using ContextMenu = System.Windows.Controls.ContextMenu;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using MenuItem = System.Windows.Controls.MenuItem;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;

namespace GlassSuite
{
    public class DockManager
    {
        private readonly MainDockWindow _mainDock;
        private readonly SidePillWindow _leftPill;
        private readonly SidePillWindow _rightPill;
        private readonly GlassStartMenuWindow _startMenu;
        private readonly GlassQuickSettingsWindow _quickSettings;
        private readonly GlassHiddenTrayWindow _hiddenTray;
        private readonly GlassCalendarWindow _calendar;
        private readonly DockThumbnailPreviewWindow _thumbPreview;
        private readonly GlassDockAppMenuWindow _appMenu;
        private ThemeConfig _cfg;

        public DockManager(
            ThemeConfig cfg,
            Action onOpenLauncher,
            Action onToggleExplorer,
            Action onToggleTerminal,
            Action onOpenStudio,
            Action onCloseExplorer,
            Action onCloseTerminal,
            Action onCloseStudio,
            Action onPresentation,
            Action onDayNight,
            Action onToggleIcons,
            Action onToggleBlur,
            Action onToggleGaming,
            Action onRightClick)
        {
            _cfg = cfg;
            _startMenu = new GlassStartMenuWindow(cfg, onToggleExplorer, onToggleTerminal, onOpenStudio, onOpenLauncher, onPresentation, onDayNight);
            _quickSettings = new GlassQuickSettingsWindow(cfg, onPresentation, onDayNight, onToggleBlur, onToggleGaming, onOpenStudio);
            _hiddenTray = new GlassHiddenTrayWindow(cfg, onOpenStudio);
            _calendar = new GlassCalendarWindow(cfg);
            _thumbPreview = new DockThumbnailPreviewWindow(cfg);
            _appMenu = new GlassDockAppMenuWindow(cfg);

            _mainDock = new MainDockWindow(
                cfg, ToggleStartMenu, onOpenLauncher, onToggleExplorer, onToggleTerminal, onOpenStudio,
                ToggleQuickSettings, ToggleCalendar, ToggleHiddenTray,
                (app, cx) => _thumbPreview.ShowForApp(app, cx, _cfg),
                () => _thumbPreview.ScheduleHide(),
                (app, cx) => { CloseAllPopups(); _appMenu.OpenForApp(app, cx, _cfg, () => _mainDock.ForceSyncApps()); },
                (cx) => { CloseAllPopups(); _appMenu.OpenWinXMenu(cx, _cfg, onToggleExplorer, onToggleTerminal, onOpenStudio); },
                (title, open, tog, cls, cx) => { CloseAllPopups(); _appMenu.OpenForGlassItem(title, open, tog, cls, cx, _cfg); },
                onCloseExplorer, onCloseTerminal, onCloseStudio,
                IsAnyPopupOpen,
                onRightClick);
            _leftPill = new SidePillWindow(cfg, isLeft: true, onClick: onOpenLauncher, onHiddenIcons: null);
            _rightPill = new SidePillWindow(cfg, isLeft: false, onClick: ToggleQuickSettings, onHiddenIcons: cx => ToggleHiddenTray(cx));

            _thumbPreview.WindowClosedByPreview += () => _mainDock.ForceSyncApps();
            _displayChangedHandler = (s, e) =>
            {
                _mainDock.Dispatcher.BeginInvoke(new Action(() => ApplyAndSync(_cfg, false)));
            };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += _displayChangedHandler;
        }

        private readonly EventHandler _displayChangedHandler;

        private bool IsAnyPopupOpen() =>
            _startMenu.IsVisible || _quickSettings.IsVisible || _hiddenTray.IsVisible || _calendar.IsVisible || _thumbPreview.IsVisible || _appMenu.IsVisible;

        public void Dispose()
        {
            try { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= _displayChangedHandler; } catch { }
            CloseAllPopups();
        }

        private void CloseAllPopups()
        {
            _startMenu.Hide();
            _quickSettings.Hide();
            _hiddenTray.Hide();
            _calendar.Hide();
            _thumbPreview.HidePreview();
            _appMenu.Hide();
        }

        private static bool WasOpenOrJustClosed(Window w, DateTime lastDeactivatedUtc) =>
            w.IsVisible || (DateTime.UtcNow - lastDeactivatedUtc).TotalMilliseconds < 320;

        private void ToggleStartMenu()
        {
            bool was = WasOpenOrJustClosed(_startMenu, _startMenu.LastDeactivatedUtc);
            CloseAllPopups();
            if (!was) _startMenu.OpenCenteredAboveDock();
        }

        private void ToggleQuickSettings()
        {
            bool was = WasOpenOrJustClosed(_quickSettings, _quickSettings.LastDeactivatedUtc);
            CloseAllPopups();
            if (!was) _quickSettings.OpenBottomRight();
        }

        private void ToggleCalendar()
        {
            bool was = WasOpenOrJustClosed(_calendar, _calendar.LastDeactivatedUtc);
            CloseAllPopups();
            if (!was) _calendar.OpenBottomRight(_cfg);
        }

        private void ToggleHiddenTray(double anchorCenterX)
        {
            bool was = WasOpenOrJustClosed(_hiddenTray, _hiddenTray.LastDeactivatedUtc);
            CloseAllPopups();
            if (!was) _hiddenTray.OpenAboveAnchor(anchorCenterX, _cfg);
        }

        public void SetAppIndicators(bool explorerOpen, bool terminalOpen, bool studioOpen)
        {
            _mainDock.SetIndicators(explorerOpen, terminalOpen, studioOpen);
        }

        public void ApplyAndSync(ThemeConfig cfg, bool hideForGaming)
        {
            _cfg = cfg;
            bool isCustom = cfg.TaskbarStyle == "floating-dock" || cfg.TaskbarStyle == "split-pills" || cfg.TaskbarStyle == "full-slim";
            bool show = isCustom && !hideForGaming;

            if (!show) { HideAll(); return; }

            bool isSplit = cfg.TaskbarStyle == "split-pills";
            _mainDock.ApplyModeAndTheme(cfg);
            if (!_mainDock.IsVisible) _mainDock.Show();

            if (isSplit)
            {
                _leftPill.ApplyTheme(cfg);
                _rightPill.ApplyTheme(cfg);
                if (!_leftPill.IsVisible) _leftPill.Show();
                if (!_rightPill.IsVisible) _rightPill.Show();
            }
            else
            {
                _leftPill.Hide();
                _rightPill.Hide();
            }

            _startMenu.ApplyTheme(cfg);
            _quickSettings.ApplyTheme(cfg);
        }

        public void HideAll()
        {
            _mainDock.Hide();
            _leftPill.Hide();
            _rightPill.Hide();
            CloseAllPopups();
        }
    }

    // ==================== MAIN FLOATING GLASS DOCK ====================
    internal class MainDockWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly DockPanel _layout;
        private readonly StackPanel _leftFullWeather, _centerApps, _trayIcons;
        private readonly Border _inlineDivider, _inlineTray, _clockBtn, _hiddenIconsBtn, _showDesktopBtn;
        private readonly TextBlock _clockTime, _clockDate, _leftWeatherTxt;
        private readonly DispatcherTimer _timer;
        private readonly Action _onStart, _onLauncher, _onExplorer, _onTerminal, _onStudio, _onCloseExplorer, _onCloseTerminal, _onCloseStudio, _onTray, _onClock, _onRightClick, _onHideHover;
        private readonly Action<double> _onHiddenIcons, _onStartRightClick;
        private readonly Action<DockAppEntry, double> _onHoverApp, _onAppRightClick;
        private readonly Action<string, bool, Action, Action, double> _onGlassRightClick;
        private readonly Func<bool> _isAnyPopupOpen;
        private readonly DispatcherTimer _hideTimer;
        private ThemeConfig _cfg;
        private bool _expOpen, _termOpen, _studioOpen = true;
        private bool _isAutoHidden;
        private double _shownTop;
        private List<DockAppEntry> _realApps = new List<DockAppEntry>();
        private string _lastAppsSignature = "";
        private bool _lastMuted;
        private int _lastBatPct = -1;
        private bool _lastCharging;

        public MainDockWindow(
            ThemeConfig cfg,
            Action onStart, Action onLauncher, Action onExplorer, Action onTerminal, Action onStudio,
            Action onTray, Action onClock, Action<double> onHiddenIcons,
            Action<DockAppEntry, double> onHoverApp, Action onHideHover,
            Action<DockAppEntry, double> onAppRightClick,
            Action<double> onStartRightClick,
            Action<string, bool, Action, Action, double> onGlassRightClick,
            Action onCloseExplorer, Action onCloseTerminal, Action onCloseStudio,
            Func<bool> isAnyPopupOpen,
            Action onRightClick)
        {
            _cfg = cfg;
            _onStart = onStart; _onLauncher = onLauncher; _onExplorer = onExplorer; _onTerminal = onTerminal;
            _onStudio = onStudio; _onCloseExplorer = onCloseExplorer; _onCloseTerminal = onCloseTerminal; _onCloseStudio = onCloseStudio;
            _onTray = onTray; _onClock = onClock; _onHiddenIcons = onHiddenIcons;
            _onHoverApp = onHoverApp; _onHideHover = onHideHover;
            _onAppRightClick = onAppRightClick; _onStartRightClick = onStartRightClick; _onGlassRightClick = onGlassRightClick;
            _isAnyPopupOpen = isAnyPopupOpen; _onRightClick = onRightClick;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            GlassUI.ApplyRazorSharpRendering(this);
            SourceInitialized += (s, e) => NativeWin32.MakeNoActivateToolWindow(this);
            MouseRightButtonUp += (s, e) => { e.Handled = true; _onRightClick?.Invoke(); };

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: cfg.CornerRadius + 2, hasOuterShadow: true);
            _layout = new DockPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };

            _leftFullWeather = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            _leftWeatherTxt = new TextBlock { Text = "✦ Liquid Glass · 144Hz", FontSize = 11.5 };
            _leftFullWeather.Children.Add(_leftWeatherTxt);
            DockPanel.SetDock(_leftFullWeather, Dock.Left);

            _showDesktopBtn = new Border
            {
                Width = 8, Height = 26, CornerRadius = new CornerRadius(3), Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Background = Brushes.Transparent,
                BorderThickness = new Thickness(1, 0, 0, 0), ToolTip = "Show Desktop (Win+D)"
            };
            _showDesktopBtn.SetResourceReference(Border.BorderBrushProperty, "Divider");
            _showDesktopBtn.MouseEnter += (s, e) => _showDesktopBtn.SetResourceReference(Border.BackgroundProperty, "HoverBg");
            _showDesktopBtn.MouseLeave += (s, e) => _showDesktopBtn.Background = Brushes.Transparent;
            _showDesktopBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            _showDesktopBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; NativeWin32.SendWinKeyCombo(0x44); };
            DockPanel.SetDock(_showDesktopBtn, Dock.Right);

            var clkStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _clockTime = new TextBlock { Text = "18:55", FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
            _clockDate = new TextBlock { Text = "14/12/2026", FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Right };
            clkStack.Children.Add(_clockTime);
            clkStack.Children.Add(_clockDate);

            _clockBtn = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(7, 4, 7, 4), Cursor = Cursors.Hand, Child = clkStack, ToolTip = "Glass Calendar & Notifications" };
            _clockBtn.MouseEnter += (s, e) => _clockBtn.Background = GlassUI.Brush(_cfg.LightMode ? Color.FromArgb(20, 15, 23, 42) : Color.FromArgb(26, 255, 255, 255));
            _clockBtn.MouseLeave += (s, e) => _clockBtn.Background = Brushes.Transparent;
            _clockBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            _clockBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; _onClock?.Invoke(); };
            DockPanel.SetDock(_clockBtn, Dock.Right);

            _trayIcons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _inlineTray = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(7, 6, 7, 6), Cursor = Cursors.Hand, Child = _trayIcons, ToolTip = "Quick Settings · Scroll: Volume · Middle-click: Mute" };
            _inlineTray.MouseEnter += (s, e) => _inlineTray.Background = GlassUI.Brush(_cfg.LightMode ? Color.FromArgb(20, 15, 23, 42) : Color.FromArgb(26, 255, 255, 255));
            _inlineTray.MouseLeave += (s, e) => _inlineTray.Background = Brushes.Transparent;
            _inlineTray.MouseLeftButtonDown += (s, e) => e.Handled = true;
            _inlineTray.MouseLeftButtonUp += (s, e) => { e.Handled = true; _onTray?.Invoke(); };
            _inlineTray.MouseRightButtonUp += (s, e) => { e.Handled = true; Launch("ms-settings:sound"); };
            _inlineTray.MouseWheel += (s, e) =>
            {
                e.Handled = true;
                int cur = NativeWin32.GetMasterVolumePercent();
                int next = Math.Max(0, Math.Min(100, cur + (e.Delta > 0 ? 4 : -4)));
                NativeWin32.SetMasterVolumePercent(next);
                RefreshTrayIconsIfChanged();
            };
            _inlineTray.MouseDown += (s, e) =>
            {
                if (e.ChangedButton == MouseButton.Middle)
                {
                    e.Handled = true;
                    NativeWin32.SendMediaKey(NativeWin32.VK_VOLUME_MUTE);
                    RefreshTrayIconsIfChanged();
                }
            };
            DockPanel.SetDock(_inlineTray, Dock.Right);

            _hiddenIconsBtn = new Border
            {
                Width = 26, Height = 30, CornerRadius = new CornerRadius(8), Margin = new Thickness(2, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Background = Brushes.Transparent,
                ToolTip = "Hidden Icons (100% Glass Popup)"
            };
            _hiddenIconsBtn.MouseEnter += (s, e) => _hiddenIconsBtn.Background = GlassUI.Brush(_cfg.LightMode ? Color.FromArgb(20, 15, 23, 42) : Color.FromArgb(26, 255, 255, 255));
            _hiddenIconsBtn.MouseLeave += (s, e) => _hiddenIconsBtn.Background = Brushes.Transparent;
            _hiddenIconsBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            _hiddenIconsBtn.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                var pt = _hiddenIconsBtn.PointToScreen(new System.Windows.Point(_hiddenIconsBtn.ActualWidth / 2, 0));
                var src = PresentationSource.FromVisual(this);
                double dpiX = src?.CompositionTarget?.TransformToDevice.M11 ?? 1.25;
                _onHiddenIcons?.Invoke(pt.X / dpiX);
            };
            DockPanel.SetDock(_hiddenIconsBtn, Dock.Right);

            _inlineDivider = new Border { Width = 1, Height = 22, Margin = new Thickness(6, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(_inlineDivider, Dock.Right);

            _centerApps = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

            _layout.Children.Add(_leftFullWeather);
            _layout.Children.Add(_showDesktopBtn);
            _layout.Children.Add(_clockBtn);
            _layout.Children.Add(_inlineTray);
            _layout.Children.Add(_hiddenIconsBtn);
            _layout.Children.Add(_inlineDivider);
            _layout.Children.Add(_centerApps);

            _glassCard.CardContent = _layout;
            Content = _glassCard;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            _timer.Tick += (s, e) => { UpdateClock(); SyncRealTaskbarApps(); RefreshTrayIconsIfChanged(); };
            _timer.Start();

            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            _hideTimer.Tick += (s, e) => { TaskbarSync.TrackForegroundWindow(); CheckSmartAutoHide(); };
            _hideTimer.Start();

            Loaded += (s, e) => { UpdateClock(); SyncRealTaskbarApps(force: true); ApplyModeAndTheme(_cfg); };
        }

        private void CheckSmartAutoHide()
        {
            if (!IsVisible) return;
            if (!_cfg.SmartAutoHide || (_isAnyPopupOpen != null && _isAnyPopupOpen()))
            {
                if (_isAutoHidden) SetDockHiddenState(false);
                return;
            }

            try
            {
                var pt = System.Windows.Forms.Control.MousePosition;
                var screen = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                bool mouseNearBottom = pt.Y >= screen.Height - (_isAutoHidden ? 8 : 78);

                if (mouseNearBottom)
                {
                    if (_isAutoHidden) SetDockHiddenState(false);
                }
                else
                {
                    bool covered = NativeWin32.IsForegroundCoveringDock();
                    if (covered && !_isAutoHidden) SetDockHiddenState(true);
                    else if (!covered && _isAutoHidden) SetDockHiddenState(false);
                }
            }
            catch { }
        }

        private void SetDockHiddenState(bool hide)
        {
            _isAutoHidden = hide;
            double sh = SystemParameters.PrimaryScreenHeight;
            double targetTop = hide ? sh - 2 : _shownTop;
            double targetOp = hide ? 0.02 : 1.0;

            var topAnim = new System.Windows.Media.Animation.DoubleAnimation(targetTop, TimeSpan.FromMilliseconds(190))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            };
            var opAnim = new System.Windows.Media.Animation.DoubleAnimation(targetOp, TimeSpan.FromMilliseconds(160));
            BeginAnimation(Window.TopProperty, topAnim);
            BeginAnimation(UIElement.OpacityProperty, opAnim);
        }

        private void RefreshTrayIconsIfChanged()
        {
            try
            {
                bool muted = NativeWin32.IsMasterVolumeMuted();
                var pwr = SystemInformation.PowerStatus;
                int bat = (int)Math.Round(pwr.BatteryLifePercent * 100);
                bool chg = pwr.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
                if (muted != _lastMuted || Math.Abs(bat - _lastBatPct) >= 2 || chg != _lastCharging)
                {
                    _lastMuted = muted; _lastBatPct = bat; _lastCharging = chg;
                    BuildTrayIcons();
                }
            }
            catch { }
        }

        private void BuildTrayIcons()
        {
            _trayIcons.Children.Clear();
            var stroke = GlassUI.TextPrimary(_cfg.LightMode);
            _hiddenIconsBtn.Child = GlassUI.IconChevronUp(stroke);

            var w = GlassUI.IconWifi(stroke);
            if (w is FrameworkElement fe1) fe1.Margin = new Thickness(0, 0, 7, 0);
            _trayIcons.Children.Add(w);

            bool muted = NativeWin32.IsMasterVolumeMuted();
            var spk = muted ? GlassUI.IconSpeakerMuted(stroke) : GlassUI.IconSpeaker(stroke);
            if (spk is FrameworkElement fe2) fe2.Margin = new Thickness(0, 0, 7, 0);
            _trayIcons.Children.Add(spk);

            var pwr = SystemInformation.PowerStatus;
            bool chg = pwr.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
            var bat = GlassUI.IconBattery(stroke, pwr.BatteryLifePercent, chg);
            if (bat is FrameworkElement fe3) fe3.ToolTip = $"Baterai {(int)Math.Round(pwr.BatteryLifePercent * 100)}% ({(chg ? "Charging / AC" : "Battery")})";
            _trayIcons.Children.Add(bat);
        }

        public void ForceSyncApps() => SyncRealTaskbarApps(force: true);

        private void SyncRealTaskbarApps(bool force = false)
        {
            try
            {
                int maxApps = _cfg.TaskbarStyle == "split-pills" ? 12 : 14;
                var apps = TaskbarSync.GetDockApps(maxApps);
                string sig = string.Join("|", apps.Select(a => $"{a.Key}:{(a.IsRunning ? 1 : 0)}:{(a.IsActive ? 1 : 0)}"));
                if (!force && sig == _lastAppsSignature) return;
                _lastAppsSignature = sig;
                _realApps = apps;
                UpdateDockWidthAndGlass();
                RebuildIcons();
            }
            catch { }
        }

        public void SetIndicators(bool exp, bool term, bool studio)
        {
            _expOpen = exp; _termOpen = term; _studioOpen = studio;
            RebuildIcons();
        }

        private double GetControlCenterX(FrameworkElement fe)
        {
            var pt = fe.PointToScreen(new System.Windows.Point(fe.ActualWidth / 2, 0));
            var src = PresentationSource.FromVisual(this);
            double dpiX = src?.CompositionTarget?.TransformToDevice.M11 ?? 1.25;
            return pt.X / dpiX;
        }

        private void RebuildIcons()
        {
            _centerApps.Children.Clear();
            var stroke = GlassUI.TextPrimary(_cfg.LightMode);

            // Core Glass Suite icons (with Windows 11 Win+X / Jump-List right-click!)
            var bStart = MakeDockIcon(GlassUI.IconStart(_cfg.AccentHex), "Glass Start Menu (Klik kanan: System Menu)", _onStart, active: false, running: false);
            bStart.MouseRightButtonUp += (s, e) => { e.Handled = true; _onStartRightClick?.Invoke(GetControlCenterX(bStart)); };
            _centerApps.Children.Add(bStart);

            var bSearch = MakeDockIcon(GlassUI.IconSearch(stroke), "Glass Launcher (Ctrl+Space)", _onLauncher, active: false, running: false);
            bSearch.MouseRightButtonUp += (s, e) => { e.Handled = true; _onGlassRightClick?.Invoke("Glass Launcher", false, _onLauncher, null, GetControlCenterX(bSearch)); };
            _centerApps.Children.Add(bSearch);

            var bExp = MakeDockIcon(GlassUI.IconFolder(), "Glass File Explorer", _onExplorer, active: _expOpen, running: _expOpen);
            bExp.MouseRightButtonUp += (s, e) => { e.Handled = true; _onGlassRightClick?.Invoke("Glass Explorer", _expOpen, _onExplorer, _onCloseExplorer, GetControlCenterX(bExp)); };
            _centerApps.Children.Add(bExp);

            var bTerm = MakeDockIcon(GlassUI.IconTerminal(_cfg.AccentHex, stroke), "Glass PowerShell Terminal", _onTerminal, active: _termOpen, running: _termOpen);
            bTerm.MouseRightButtonUp += (s, e) => { e.Handled = true; _onGlassRightClick?.Invoke("Glass Terminal", _termOpen, _onTerminal, _onCloseTerminal, GetControlCenterX(bTerm)); };
            _centerApps.Children.Add(bTerm);

            var bStudio = MakeDockIcon(GlassUI.IconSparkle(_cfg.AccentHex), "Glass Theme Studio", _onStudio, active: _studioOpen, running: _studioOpen);
            bStudio.MouseRightButtonUp += (s, e) => { e.Handled = true; _onGlassRightClick?.Invoke("Theme Studio", _studioOpen, _onStudio, _onCloseStudio, GetControlCenterX(bStudio)); };
            _centerApps.Children.Add(bStudio);

            // Real Windows Taskbar Pinned + Live Running Apps!
            if (_realApps != null && _realApps.Count > 0)
            {
                var sep = new Border
                {
                    Width = 1, Height = 20, Margin = new Thickness(5, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = GlassUI.DividerBrush(_cfg.LightMode)
                };
                _centerApps.Children.Add(sep);

                foreach (var app in _realApps)
                {
                    var captured = app;
                    UIElement iconEl;
                    if (captured.Icon != null)
                    {
                        var img = new System.Windows.Controls.Image { Source = captured.Icon, Width = 22, Height = 22 };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        iconEl = img;
                    }
                    else
                    {
                        string ch = string.IsNullOrEmpty(captured.Name) ? "•" : captured.Name.Substring(0, 1).ToUpperInvariant();
                        iconEl = new TextBlock { Text = ch, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = stroke };
                    }
                    var btn = MakeDockIcon(iconEl, captured.Name, () =>
                    {
                        _onHideHover?.Invoke();
                        TaskbarSync.ActivateOrLaunch(captured);
                        SyncRealTaskbarApps(force: true);
                    }, active: captured.IsActive, running: captured.IsRunning);
                    btn.MouseDown += (s, e) =>
                    {
                        if (e.ChangedButton == MouseButton.Middle)
                        {
                            e.Handled = true;
                            TaskbarSync.LaunchNewInstance(captured);
                        }
                    };
                    if (captured.IsRunning)
                    {
                        btn.MouseEnter += (s, e) =>
                        {
                            try { _onHoverApp?.Invoke(captured, GetControlCenterX(btn)); } catch { }
                        };
                        btn.MouseLeave += (s, e) => _onHideHover?.Invoke();
                    }
                    // Pure Optical-Glass Right-Click Jump-List (Close / Minimize / New Window / Admin / Pin-Unpin / End Task)
                    btn.MouseRightButtonDown += (s, e) => e.Handled = true;
                    btn.MouseRightButtonUp += (s, e) =>
                    {
                        e.Handled = true;
                        _onHideHover?.Invoke();
                        _onAppRightClick?.Invoke(captured, GetControlCenterX(btn));
                    };
                    _centerApps.Children.Add(btn);
                }
            }

            BuildTrayIcons();
        }

        private Border MakeDockIcon(UIElement icon, string tip, Action onClick, bool active, bool running)
        {
            var g = new Grid { Width = 38, Height = 38 };
            icon.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            icon.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            g.Children.Add(icon);

            if (active || running)
            {
                var accCol = GlassUI.Hex(_cfg.AccentHex);
                var pill = new Border
                {
                    Width = active ? 16 : 6,
                    Height = 3,
                    CornerRadius = new CornerRadius(1.5),
                    Background = active ? GlassUI.Brush(accCol) : GlassUI.TextSecondary(_cfg.LightMode),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 2.5),
                    Effect = active ? new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 7, ShadowDepth = 0, Opacity = 0.75, Color = accCol } : null
                };
                g.Children.Add(pill);
            }

            var activeBg = GlassUI.Brush(_cfg.LightMode ? Color.FromArgb(24, 15, 23, 42) : Color.FromArgb(36, 255, 255, 255));
            var hoverBg = GlassUI.Brush(_cfg.LightMode ? Color.FromArgb(18, 15, 23, 42) : Color.FromArgb(24, 255, 255, 255));
            var b = new Border
            {
                Width = 38, Height = 38, CornerRadius = new CornerRadius(11),
                Margin = new Thickness(2, 0, 2, 0),
                Background = active ? activeBg : Brushes.Transparent,
                Cursor = Cursors.Hand, ToolTip = tip, Child = g
            };
            b.MouseEnter += (s, e) => b.Background = hoverBg;
            b.MouseLeave += (s, e) => b.Background = active ? activeBg : Brushes.Transparent;
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick?.Invoke(); };
            return b;
        }

        private void UpdateDockWidthAndGlass()
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            int totalIcons = 5 + (_realApps?.Count ?? 0);
            double iconsW = totalIcons * 42 + ((_realApps?.Count ?? 0) > 0 ? 12 : 0);

            if (_cfg.TaskbarStyle == "full-slim")
            {
                Height = 48; Width = sw; Left = 0; _shownTop = sh - Height;
                if (!_isAutoHidden) { BeginAnimation(Window.TopProperty, null); Top = _shownTop; }
            }
            else if (_cfg.TaskbarStyle == "split-pills")
            {
                double maxCenter = sw - 340;
                double cardW = Math.Min(maxCenter, Math.Max(256, iconsW + 26));
                Height = 52 + pad * 2; Width = cardW + pad * 2;
                Left = (sw - Width) / 2.0; _shownTop = sh - 52 - 12 - pad;
                if (!_isAutoHidden) { BeginAnimation(Window.TopProperty, null); Top = _shownTop; }
            }
            else
            {
                double maxDock = sw - 36;
                double cardW = Math.Min(maxDock, Math.Max(452, iconsW + 242));
                Height = 52 + pad * 2; Width = cardW + pad * 2;
                Left = (sw - Width) / 2.0; _shownTop = sh - 52 - 12 - pad;
                if (!_isAutoHidden) { BeginAnimation(Window.TopProperty, null); Top = _shownTop; }
            }
            _glassCard.UpdateGlass(this, _cfg, tintScale: 0.78, glassOpacity: 0.90);
        }

        private void UpdateClock()
        {
            var now = DateTime.Now;
            _clockTime.Text = now.ToString("HH:mm");
            _clockDate.Text = now.ToString("dd/MM/yyyy");
        }

        public void ApplyModeAndTheme(ThemeConfig cfg)
        {
            _cfg = cfg;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            double rad = Math.Min(26, cfg.CornerRadius + 2);

            if (cfg.TaskbarStyle == "full-slim")
            {
                _glassCard.Margin = new Thickness(0);
                _glassCard.SetCornerRadius(0);
                _leftFullWeather.Visibility = Visibility.Visible;
                _inlineDivider.Visibility = Visibility.Collapsed;
                _hiddenIconsBtn.Visibility = Visibility.Visible;
                _inlineTray.Visibility = Visibility.Visible;
                _clockBtn.Visibility = Visibility.Visible;
                _showDesktopBtn.Visibility = Visibility.Visible;
            }
            else if (cfg.TaskbarStyle == "split-pills")
            {
                _glassCard.Margin = new Thickness(pad);
                _glassCard.SetCornerRadius(rad);
                _leftFullWeather.Visibility = Visibility.Collapsed;
                _inlineDivider.Visibility = Visibility.Collapsed;
                _hiddenIconsBtn.Visibility = Visibility.Collapsed;
                _inlineTray.Visibility = Visibility.Collapsed;
                _clockBtn.Visibility = Visibility.Collapsed;
                _showDesktopBtn.Visibility = Visibility.Collapsed;
            }
            else
            {
                _glassCard.Margin = new Thickness(pad);
                _glassCard.SetCornerRadius(rad);
                _leftFullWeather.Visibility = Visibility.Collapsed;
                _inlineDivider.Visibility = Visibility.Visible;
                _hiddenIconsBtn.Visibility = Visibility.Visible;
                _inlineTray.Visibility = Visibility.Visible;
                _clockBtn.Visibility = Visibility.Visible;
                _showDesktopBtn.Visibility = Visibility.Visible;
            }

            _inlineDivider.Background = GlassUI.DividerBrush(cfg.LightMode);
            _clockTime.Foreground = GlassUI.TextPrimary(cfg.LightMode);
            _clockDate.Foreground = GlassUI.TextSecondary(cfg.LightMode);
            _leftWeatherTxt.Foreground = GlassUI.TextSecondary(cfg.LightMode);
            _leftWeatherTxt.Text = $"✦ {cfg.PresetName} · 144Hz";
            SyncRealTaskbarApps(force: true);
        }

        private static void Launch(string exe)
        {
            try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }); } catch { }
        }
    }

    // ==================== SPLIT PILLS SIDE ISLANDS ====================
    internal class SidePillWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly TextBlock _t1, _t2;
        private readonly Border _chevBtn;
        private readonly bool _isLeft;
        private readonly DispatcherTimer _timer;

        public SidePillWindow(ThemeConfig cfg, bool isLeft, Action onClick, Action<double> onHiddenIcons)
        {
            _isLeft = isLeft;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            GlassUI.ApplyRazorSharpRendering(this);
            Cursor = Cursors.Hand;
            Height = 52 + pad * 2;
            Width = (isLeft ? 132 : 176) + pad * 2;
            SourceInitialized += (s, e) => NativeWin32.MakeNoActivateToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: cfg.CornerRadius + 2, hasOuterShadow: true);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _t1 = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            _t2 = new TextBlock { FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(_t1);
            sp.Children.Add(_t2);

            if (!isLeft && onHiddenIcons != null)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                _chevBtn = new Border { Width = 28, Height = 30, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 8, 0), Background = Brushes.Transparent, ToolTip = "Hidden Icons (100% Glass)" };
                _chevBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
                _chevBtn.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    var pt = _chevBtn.PointToScreen(new System.Windows.Point(_chevBtn.ActualWidth / 2, 0));
                    var src = PresentationSource.FromVisual(this);
                    double dpiX = src?.CompositionTarget?.TransformToDevice.M11 ?? 1.25;
                    onHiddenIcons(pt.X / dpiX);
                };
                row.Children.Add(_chevBtn);
                row.Children.Add(sp);
                _glassCard.CardContent = row;
            }
            else
            {
                _glassCard.CardContent = sp;
            }
            Content = _glassCard;
            MouseLeftButtonUp += (s, e) => onClick?.Invoke();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _timer.Tick += (s, e) => RefreshText();
            _timer.Start();
            RefreshText();
        }

        private void RefreshText()
        {
            if (_isLeft) { _t1.Text = "🔍 Search"; _t2.Text = "Ctrl + Space"; }
            else
            {
                var pwr = SystemInformation.PowerStatus;
                _t1.Text = DateTime.Now.ToString("HH:mm");
                _t2.Text = $"{DateTime.Now:dd/MM} · {(int)Math.Round(pwr.BatteryLifePercent * 100)}%";
            }
        }

        public void ApplyTheme(ThemeConfig cfg)
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Top = sh - 52 - 12 - pad;
            Left = _isLeft ? 14 - pad : sw - (Width - pad) - 14;
            _glassCard.SetCornerRadius(Math.Min(26, cfg.CornerRadius + 2));
            _glassCard.UpdateGlass(this, cfg, tintScale: 0.78, glassOpacity: 0.90);
            _t1.Foreground = GlassUI.TextPrimary(cfg.LightMode);
            _t2.Foreground = GlassUI.TextSecondary(cfg.LightMode);
            if (_chevBtn != null) _chevBtn.Child = GlassUI.IconChevronUp(GlassUI.TextPrimary(cfg.LightMode));
        }
    }

    // ==================== CUSTOM GLASS START MENU ====================
    internal class GlassStartMenuWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly Border _searchBorder;
        private readonly TextBox _searchBox;
        private readonly UniformGrid _grid;
        private readonly TextBlock _headLbl, _userLbl;
        private readonly List<(string Name, string Glyph, string ColorHex, Action Run)> _apps;
        private ThemeConfig _cfg;
        public DateTime LastDeactivatedUtc { get; private set; } = DateTime.MinValue;

        public GlassStartMenuWindow(ThemeConfig cfg, Action onExplorer, Action onTerminal, Action onStudio, Action onLauncher, Action onPresent, Action onDayNight)
        {
            _cfg = cfg;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = 540 + pad * 2;
            Height = 360 + pad * 2;
            ShowInTaskbar = false;
            Topmost = true;
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _apps = new List<(string, string, string, Action)>
            {
                ("Explorer", "📁", "#F59E0B", onExplorer),
                ("Terminal", ">_", "#3B82F6", onTerminal),
                ("Theme Studio", "✦", "#8B5CF6", onStudio),
                ("Launcher", "🔍", "#06B6D4", onLauncher),
                ("Browser", "🌐", "#0EA5E9", () => RunExe("msedge.exe")),
                ("Notepad", "✎", "#EAB308", () => RunExe("notepad.exe")),
                ("Settings", "⚙", "#64748B", () => RunExe("ms-settings:")),
                ("Task Mgr", "⚡", "#22C55E", () => RunExe("taskmgr.exe")),
                ("Calculator", "=", "#10B981", () => RunExe("calc.exe")),
                ("Present", "🖥", "#EC4899", onPresent),
                ("Day/Night", "◐", "#A855F7", onDayNight),
                ("Win Start", "⊞", "#6DA3FF", () => NativeWin32.SendMediaKey(NativeWin32.VK_LWIN))
            };

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 20, hasOuterShadow: true);
            var dp = new DockPanel { Margin = new Thickness(20, 18, 20, 14) };

            _searchBox = new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center };
            _searchBox.TextChanged += (s, e) => RenderGrid();
            _searchBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    string q = (_searchBox.Text ?? "").Trim();
                    var hit = string.IsNullOrEmpty(q) ? _apps.FirstOrDefault() : _apps.FirstOrDefault(a => a.Name.Contains(q, StringComparison.OrdinalIgnoreCase));
                    if (hit.Run != null) { Hide(); hit.Run(); e.Handled = true; }
                }
            };
            _searchBorder = new Border { Height = 38, CornerRadius = new CornerRadius(19), BorderThickness = new Thickness(1), Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(0, 0, 0, 14), Child = _searchBox };
            DockPanel.SetDock(_searchBorder, Dock.Top);
            dp.Children.Add(_searchBorder);

            _headLbl = new TextBlock { Text = "Pinned  ·  Tier 3 Optical Glass", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 0, 0, 10) };
            DockPanel.SetDock(_headLbl, Dock.Top);
            dp.Children.Add(_headLbl);

            var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var userChip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var av = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 9, 0),
                Background = GlassUI.AccentGradient(cfg.AccentHex),
                Child = new TextBlock { Text = "D", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            _userLbl = new TextBlock { Text = "diova · ASUS TUF A15", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            userChip.Children.Add(av);
            userChip.Children.Add(_userLbl);

            var winBtn = GlassUI.MakeGlassCardButton(GlassUI.MakeText("Native Win Start", 11, "TextPrimary"), () =>
            {
                Hide(); NativeWin32.SendMediaKey(NativeWin32.VK_LWIN);
            }, radius: 9, padding: new Thickness(10, 4, 10, 4));
            DockPanel.SetDock(winBtn, Dock.Right);
            footer.Children.Add(winBtn);
            footer.Children.Add(userChip);
            DockPanel.SetDock(footer, Dock.Bottom);
            dp.Children.Add(footer);

            _grid = new UniformGrid { Columns = 6, Rows = 2 };
            dp.Children.Add(_grid);

            _glassCard.CardContent = dp;
            Content = _glassCard;
            Deactivated += (s, e) => { LastDeactivatedUtc = DateTime.UtcNow; Hide(); };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Hide(); };
        }

        private void RenderGrid()
        {
            _grid.Children.Clear();
            string q = (_searchBox.Text ?? "").Trim();
            var items = string.IsNullOrEmpty(q) ? _apps : _apps.Where(a => a.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            var t2 = GlassUI.TextSecondary(_cfg.LightMode);

            foreach (var app in items.Take(12))
            {
                var c = GlassUI.Hex(app.ColorHex);
                var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var ic = new Border
                {
                    Width = 38, Height = 38, CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 0, 0, 6),
                    Background = GlassUI.Brush(Color.FromArgb(52, c.R, c.G, c.B)),
                    BorderBrush = GlassUI.Brush(Color.FromArgb(115, c.R, c.G, c.B)),
                    BorderThickness = new Thickness(1),
                    Child = new TextBlock { Text = app.Glyph, FontSize = 15, Foreground = GlassUI.Brush(c), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold }
                };
                sp.Children.Add(ic);
                sp.Children.Add(new TextBlock { Text = app.Name, FontSize = 10.5, Foreground = t2, HorizontalAlignment = HorizontalAlignment.Center });

                var tile = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(4, 8, 4, 8), Cursor = Cursors.Hand, Child = sp };
                tile.MouseEnter += (s, e) => tile.Background = GlassUI.Brush(_cfg.LightMode ? Color.FromArgb(20, 15, 23, 42) : Color.FromArgb(26, 255, 255, 255));
                tile.MouseLeave += (s, e) => tile.Background = Brushes.Transparent;
                var run = app.Run;
                tile.MouseLeftButtonUp += (s, e) => { Hide(); run?.Invoke(); };
                _grid.Children.Add(tile);
            }
        }

        public void OpenCenteredAboveDock()
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Left = (sw - Width) / 2.0;
            Top = sh - (Height - pad) - 76;
            _searchBox.Text = "";
            Show();
            ApplyTheme(_cfg);
            GlassUI.AnimatePopupIn(this, 14);
            Activate();
            _searchBox.Focus();
        }

        public void ApplyTheme(ThemeConfig cfg)
        {
            _cfg = cfg;
            _glassCard.SetCornerRadius(Math.Min(24, cfg.CornerRadius + 4));
            _glassCard.UpdateGlass(this, cfg, tintScale: 1.05, glassOpacity: 0.94);
            _searchBorder.Background = GlassUI.Brush(cfg.LightMode ? Color.FromArgb(85, 255, 255, 255) : Color.FromArgb(20, 255, 255, 255));
            _searchBorder.BorderBrush = GlassUI.DividerBrush(cfg.LightMode);
            _searchBox.Foreground = GlassUI.TextPrimary(cfg.LightMode);
            _searchBox.CaretBrush = GlassUI.Brush(GlassUI.Hex(cfg.AccentHex));
            _headLbl.Foreground = GlassUI.TextSecondary(cfg.LightMode);
            _userLbl.Foreground = GlassUI.TextPrimary(cfg.LightMode);
            RenderGrid();
        }

        private static void RunExe(string exe)
        {
            try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }); } catch { }
        }
    }

    // ==================== CUSTOM GLASS QUICK SETTINGS (3x2 TILES + REAL BRIGHTNESS & VOLUME SLIDERS!) ====================
    internal class GlassQuickSettingsWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly UniformGrid _tiles;
        private readonly Slider _brightSlider, _volSlider;
        private readonly TextBlock _brightVal, _volVal;
        private ThemeConfig _cfg;
        private readonly Action _onPresentation, _onDayNight, _onToggleBlur, _onToggleGaming, _onStudio;
        public DateTime LastDeactivatedUtc { get; private set; } = DateTime.MinValue;

        public GlassQuickSettingsWindow(ThemeConfig cfg, Action onPresentation, Action onDayNight, Action onToggleBlur, Action onToggleGaming, Action onStudio)
        {
            _cfg = cfg;
            _onPresentation = onPresentation; _onDayNight = onDayNight; _onToggleBlur = onToggleBlur; _onToggleGaming = onToggleGaming; _onStudio = onStudio;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = 342 + pad * 2;
            Height = 358 + pad * 2;
            ShowInTaskbar = false;
            Topmost = true;
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 18, hasOuterShadow: true);
            var root = new StackPanel { Margin = new Thickness(16, 15, 16, 15) };

            _tiles = new UniformGrid { Columns = 3, Rows = 3, Margin = new Thickness(0, 0, 0, 14) };
            root.Children.Add(_tiles);

            // Real Laptop Brightness Slider (WMI)
            var bMeta = new DockPanel { Margin = new Thickness(2, 0, 2, 4) };
            _brightVal = GlassUI.MakeText("100%", 11, "AccentBrush", FontWeights.Medium, "Cascadia Code, Consolas");
            DockPanel.SetDock(_brightVal, Dock.Right);
            bMeta.Children.Add(_brightVal);
            bMeta.Children.Add(GlassUI.MakeText("Brightness", 12, "TextPrimary"));
            root.Children.Add(bMeta);

            _brightSlider = GlassUI.MakeSlimSlider(15, 100, 100, cfg.AccentHex, cfg.LightMode);
            _brightSlider.Margin = new Thickness(0, 0, 0, 12);
            _brightSlider.ValueChanged += (s, e) => _brightVal.Text = $"{(int)_brightSlider.Value}%";
            _brightSlider.PreviewMouseLeftButtonUp += (s, e) => NativeWin32.SetLaptopBrightnessAsync((int)_brightSlider.Value);
            root.Children.Add(_brightSlider);

            // Real Master Volume Slider (Core Audio COM)
            int initVol = NativeWin32.GetMasterVolumePercent();
            var vMeta = new DockPanel { Margin = new Thickness(2, 0, 2, 4) };
            _volVal = GlassUI.MakeText($"{initVol}%", 11, "AccentBrush", FontWeights.Medium, "Cascadia Code, Consolas");
            DockPanel.SetDock(_volVal, Dock.Right);
            vMeta.Children.Add(_volVal);
            vMeta.Children.Add(GlassUI.MakeText("Volume", 12, "TextPrimary"));
            root.Children.Add(vMeta);

            _volSlider = GlassUI.MakeSlimSlider(0, 100, initVol, cfg.AccentHex, cfg.LightMode);
            _volSlider.ValueChanged += (s, e) =>
            {
                int v = (int)_volSlider.Value;
                _volVal.Text = $"{v}%";
                NativeWin32.SetMasterVolumePercent(v);
            };
            root.Children.Add(_volSlider);

            _glassCard.CardContent = root;
            Content = _glassCard;
            Deactivated += (s, e) => { LastDeactivatedUtc = DateTime.UtcNow; Hide(); };
        }

        private void RebuildTiles()
        {
            _tiles.Children.Clear();
            var stroke = GlassUI.TextPrimary(_cfg.LightMode);
            void Add(UIElement icon, string label, bool active, Action click)
            {
                var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var icWrap = new Border { Height = 20, HorizontalAlignment = HorizontalAlignment.Center, Child = icon };
                var lTxt = GlassUI.MakeText(label, 10.5, "TextPrimary", FontWeights.Medium);
                lTxt.HorizontalAlignment = HorizontalAlignment.Center;
                lTxt.Margin = new Thickness(0, 5, 0, 0);
                sp.Children.Add(icWrap);
                sp.Children.Add(lTxt);
                var card = GlassUI.MakeGlassCardButton(sp, click, radius: 12, padding: new Thickness(6, 10, 6, 10), accentHighlight: active);
                card.Margin = new Thickness(4);
                _tiles.Children.Add(card);
            }
            Add(GlassUI.IconWifi(stroke), "Wi-Fi", true, () => { Hide(); try { Process.Start(new ProcessStartInfo("ms-settings:network-wifi") { UseShellExecute = true }); } catch { } });
            Add(GlassUI.IconBluetooth(stroke), "Bluetooth", false, () => { Hide(); try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch { } });
            Add(GlassUI.IconScissors(stroke), "Snip Screen", false, () => { Hide(); NativeWin32.SendWinKeyCombo(0x53, withShift: true); });
            Add(GlassUI.IconBolt(stroke), "Gaming", _cfg.AutoGamingMode, () => { _onToggleGaming(); RebuildTiles(); });
            Add(GlassUI.IconMonitor(stroke), "Present", false, () => { Hide(); _onPresentation(); });
            Add(GlassUI.IconContrast(stroke), "Glass Blur", _cfg.GlassBlurEnabled, () => { _onToggleBlur(); RebuildTiles(); });
            Add(_cfg.LightMode ? GlassUI.IconSun(stroke) : GlassUI.IconMoon(stroke), "Day/Night", _cfg.LightMode, () => { _onDayNight(); RebuildTiles(); });
            Add(GlassUI.IconHeadphones(stroke), "Sound Out", false, () => { Hide(); try { Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true }); } catch { } });
            Add(GlassUI.IconSparkle(_cfg.AccentHex), "Studio", true, () => { Hide(); _onStudio(); });
        }

        public void OpenBottomRight()
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Left = sw - (Width - pad) - 16;
            Top = sh - (Height - pad) - 76;
            _volSlider.Value = NativeWin32.GetMasterVolumePercent();
            Show();
            ApplyTheme(_cfg);
            GlassUI.AnimatePopupIn(this, 14);
            Activate();
        }

        public void ApplyTheme(ThemeConfig cfg)
        {
            _cfg = cfg;
            _glassCard.SetCornerRadius(Math.Min(22, cfg.CornerRadius + 2));
            _glassCard.UpdateGlass(this, cfg, tintScale: 1.05, glassOpacity: 0.94);
            _brightVal.Foreground = GlassUI.Brush(GlassUI.Hex(cfg.AccentHex));
            _volVal.Foreground = GlassUI.Brush(GlassUI.Hex(cfg.AccentHex));
            GlassUI.ApplySlimSliderTemplate(_brightSlider, cfg.AccentHex, cfg.LightMode);
            GlassUI.ApplySlimSliderTemplate(_volSlider, cfg.AccentHex, cfg.LightMode);
            RebuildTiles();
        }
    }
}
