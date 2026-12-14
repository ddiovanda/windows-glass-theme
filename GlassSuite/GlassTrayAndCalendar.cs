using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using ContextMenu = System.Windows.Controls.ContextMenu;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using MenuItem = System.Windows.Controls.MenuItem;
using Orientation = System.Windows.Controls.Orientation;

namespace GlassSuite
{
    public class BackgroundTrayApp
    {
        public string ProcessName { get; set; }
        public string DisplayName { get; set; }
        public string ExePath { get; set; }
        public int Pid { get; set; }
        public IntPtr MainHwnd { get; set; }
        public ImageSource Icon { get; set; }
    }

    /// <summary>
    /// 100% Self-Built Optical-Glass Hidden Icons Overflow Popup!
    /// NEVER opens or flashes the native Windows Taskbar — reads real running background tray apps
    /// directly from Windows NotifyIconSettings + live processes with native HD icons.
    /// </summary>
    public class GlassHiddenTrayWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly UniformGrid _grid;
        private readonly TextBlock _countTxt;
        private readonly Action _onOpenStudio;
        private ThemeConfig _cfg;
        private bool _contextMenuOpen;
        public DateTime LastDeactivatedUtc { get; private set; } = DateTime.MinValue;

        private static readonly HashSet<string> IgnoreProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "powershell", "pwsh", "cmd", "conhost", "rundll32", "svchost",
            "monotificationux", "python", "pythonw", "chrome", "msedge", "firefox",
            "antigravity", "code", "searchhost", "shellexperiencehost", "nvdisplay.container", "rzappengine"
        };

        private static readonly Dictionary<string, string> KnownFolderGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["{6D809377-6AF0-444B-8957-A3773F02200E}"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            ["{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}"] = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            ["{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}"] = Environment.GetFolderPath(Environment.SpecialFolder.System),
            ["{F38BF404-1D43-42F2-9305-67DE0B28FC23}"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows)
        };

        public GlassHiddenTrayWindow(ThemeConfig cfg, Action onOpenStudio)
        {
            _cfg = cfg;
            _onOpenStudio = onOpenStudio;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            GlassUI.ApplyRazorSharpRendering(this);
            Width = 248 + pad * 2;
            Height = 200 + pad * 2;
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 16, hasOuterShadow: true);
            var root = new StackPanel { Margin = new Thickness(12, 11, 12, 12) };

            var head = new DockPanel { Margin = new Thickness(2, 0, 2, 8) };
            var refBtn = GlassUI.MakeGlassCardButton(GlassUI.MakeText("↻", 10.5, "TextSecondary"), () => BuildGrid(ScanRunningTrayApps()), 6, new Thickness(6, 1, 6, 1));
            refBtn.Margin = new Thickness(6, 0, 0, 0);
            refBtn.ToolTip = "Refresh background apps";
            DockPanel.SetDock(refBtn, Dock.Right);
            _countTxt = GlassUI.MakeText("0 active", 10, "TextMuted", fontFamily: "Cascadia Code, Consolas");
            _countTxt.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(_countTxt, Dock.Right);
            head.Children.Add(refBtn);
            head.Children.Add(_countTxt);
            var hLbl = GlassUI.MakeText("HIDDEN ICONS", 10, "TextSecondary", FontWeights.SemiBold);
            hLbl.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(hLbl);
            root.Children.Add(head);

            _grid = new UniformGrid { Columns = 4 };
            root.Children.Add(_grid);

            _glassCard.CardContent = root;
            Content = _glassCard;
            Deactivated += (s, e) =>
            {
                if (_contextMenuOpen) return;
                LastDeactivatedUtc = DateTime.UtcNow;
                Hide();
            };
        }

        public void OpenAboveAnchor(double anchorCenterX, ThemeConfig cfg)
        {
            _cfg = cfg;
            var apps = ScanRunningTrayApps();
            BuildGrid(apps);

            int rows = Math.Max(1, (int)Math.Ceiling(apps.Count / 4.0));
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            double cardH = 44 + rows * 46;
            Height = Math.Min(340, cardH) + pad * 2;

            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            Left = Math.Max(8 - pad, Math.Min(sw - Width + pad - 8, anchorCenterX - Width / 2.0));
            Top = sh - (Height - pad) - 74;

            Show();
            _glassCard.SetCornerRadius(Math.Min(20, cfg.CornerRadius));
            _glassCard.UpdateGlass(this, cfg, tintScale: 1.05, glassOpacity: 0.95);
            GlassUI.AnimatePopupIn(this, 10);
            Activate();
        }

        private List<BackgroundTrayApp> ScanRunningTrayApps()
        {
            // Snapshot and immediately Dispose all Process handles (zero OS handle leaks!)
            var running = new Dictionary<string, (int Pid, IntPtr MainHwnd, string ExePath)>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    string pn = p.ProcessName;
                    if (!string.IsNullOrEmpty(pn) && !running.ContainsKey(pn))
                    {
                        IntPtr hwnd = IntPtr.Zero;
                        string exe = "";
                        try { hwnd = p.MainWindowHandle; } catch { }
                        try { exe = p.MainModule?.FileName ?? ""; } catch { }
                        running[pn] = (p.Id, hwnd, exe);
                    }
                }
                catch { }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }

            var list = new List<BackgroundTrayApp>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings", false);
                if (root != null)
                {
                    foreach (string sub in root.GetSubKeyNames())
                    {
                        try
                        {
                            using var k = root.OpenSubKey(sub, false);
                            string rawExe = k?.GetValue("ExecutablePath") as string;
                            if (string.IsNullOrWhiteSpace(rawExe)) continue;

                            string exe = rawExe;
                            foreach (var kv in KnownFolderGuids)
                                exe = exe.Replace(kv.Key, kv.Value, StringComparison.OrdinalIgnoreCase);

                            string pn = Path.GetFileNameWithoutExtension(exe);
                            if (string.IsNullOrWhiteSpace(pn) || IgnoreProcs.Contains(pn) || !seen.Add(pn)) continue;
                            if (!running.TryGetValue(pn, out var procInfo)) continue;

                            string tip = (k.GetValue("InitialTooltip") as string)?.Trim();
                            string disp = !string.IsNullOrWhiteSpace(tip) ? tip : PrettyName(pn);
                            string resolvedExe = File.Exists(exe) ? exe : procInfo.ExePath;

                            list.Add(new BackgroundTrayApp
                            {
                                ProcessName = pn,
                                DisplayName = disp,
                                ExePath = resolvedExe,
                                Pid = procInfo.Pid,
                                MainHwnd = procInfo.MainHwnd,
                                Icon = TaskbarSync.GetIconForPath(resolvedExe)
                            });
                        }
                        catch { }
                    }
                }
            }
            catch { }

            // Always ensure GlassSuite itself is accessible cleanly
            if (!seen.Contains("GlassSuite"))
            {
                string myExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GlassSuite.exe");
                list.Insert(0, new BackgroundTrayApp
                {
                    ProcessName = "GlassSuite",
                    DisplayName = "Glass Theme Studio (100% Offline)",
                    ExePath = myExe,
                    Icon = TaskbarSync.GetIconForPath(myExe)
                });
            }

            return list.OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase).Take(20).ToList();
        }

        private static string PrettyName(string pn)
        {
            if (pn.Equals("nvcontainer", StringComparison.OrdinalIgnoreCase)) return "NVIDIA Container";
            if (pn.Equals("idman", StringComparison.OrdinalIgnoreCase)) return "Internet Download Manager";
            if (pn.Equals("razerappengine", StringComparison.OrdinalIgnoreCase)) return "Razer Synapse";
            if (pn.Equals("armourycrate.usersessionhelper", StringComparison.OrdinalIgnoreCase)) return "ASUS Armoury Crate";
            if (pn.Equals("whatsapp.root", StringComparison.OrdinalIgnoreCase)) return "WhatsApp";
            if (pn.Equals("phoneexperiencehost", StringComparison.OrdinalIgnoreCase)) return "Phone Link";
            if (pn.Equals("radeonsoftware", StringComparison.OrdinalIgnoreCase)) return "AMD Radeon Software";
            if (pn.Equals("geminiapplauncher", StringComparison.OrdinalIgnoreCase)) return "Google Gemini";
            return pn;
        }

        private void BuildGrid(List<BackgroundTrayApp> apps)
        {
            _grid.Children.Clear();
            _countTxt.Text = $"{apps.Count} active";
            var stroke = GlassUI.TextPrimary(_cfg.LightMode);

            foreach (var app in apps)
            {
                var captured = app;
                UIElement iconEl;
                if (captured.ProcessName.Equals("GlassSuite", StringComparison.OrdinalIgnoreCase))
                {
                    iconEl = GlassUI.IconSparkle(_cfg.AccentHex);
                }
                else if (captured.Icon != null)
                {
                    var img = new System.Windows.Controls.Image { Source = captured.Icon, Width = 22, Height = 22 };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    iconEl = img;
                }
                else
                {
                    string ch = captured.DisplayName.Substring(0, 1).ToUpperInvariant();
                    iconEl = new TextBlock { Text = ch, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = stroke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                }

                var tile = new Border
                {
                    Width = 48, Height = 42, CornerRadius = new CornerRadius(10), Margin = new Thickness(3),
                    Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = captured.DisplayName,
                    Child = new Grid { Children = { iconEl } }
                };
                tile.MouseEnter += (s, e) => tile.SetResourceReference(Border.BackgroundProperty, "HoverBg");
                tile.MouseLeave += (s, e) => tile.Background = Brushes.Transparent;
                tile.MouseLeftButtonUp += (s, e) => { Hide(); ActivateTrayApp(captured); };

                var menu = new ContextMenu();
                menu.Opened += (s, e) => _contextMenuOpen = true;
                menu.Closed += (s, e) => _contextMenuOpen = false;
                var mOpen = new MenuItem { Header = $"Open {captured.DisplayName}" };
                mOpen.Click += (s, e) => { Hide(); ActivateTrayApp(captured); };
                menu.Items.Add(mOpen);

                if (!string.IsNullOrEmpty(captured.ExePath) && File.Exists(captured.ExePath))
                {
                    var mLoc = new MenuItem { Header = "Open File Location" };
                    mLoc.Click += (s, e) => { Hide(); try { Process.Start("explorer.exe", $"/select,\"{captured.ExePath}\""); } catch { } };
                    menu.Items.Add(mLoc);
                }

                if (!captured.ProcessName.Equals("GlassSuite", StringComparison.OrdinalIgnoreCase) && captured.Pid > 0)
                {
                    menu.Items.Add(new Separator());
                    var mEnd = new MenuItem { Header = "End Background Process" };
                    mEnd.Click += (s, e) =>
                    {
                        try { Process.GetProcessById(captured.Pid).Kill(); } catch { }
                        Hide();
                    };
                    menu.Items.Add(mEnd);
                }
                tile.ContextMenu = menu;
                _grid.Children.Add(tile);
            }
        }

        private void ActivateTrayApp(BackgroundTrayApp app)
        {
            if (app.ProcessName.Equals("GlassSuite", StringComparison.OrdinalIgnoreCase))
            {
                _onOpenStudio?.Invoke();
                return;
            }
            if (app.MainHwnd != IntPtr.Zero)
            {
                TaskbarSync.ActivateOrLaunch(new DockAppEntry { Hwnd = app.MainHwnd });
                return;
            }
            if (app.ProcessName.Equals("nvcontainer", StringComparison.OrdinalIgnoreCase))
            {
                try { Process.Start(new ProcessStartInfo("nvcplui.exe") { UseShellExecute = true }); } catch { }
                return;
            }
            if (!string.IsNullOrEmpty(app.ExePath) && File.Exists(app.ExePath))
            {
                try { Process.Start(new ProcessStartInfo(app.ExePath) { UseShellExecute = true }); } catch { }
            }
        }
    }

    /// <summary>
    /// Optical-Glass Mini Calendar + Notification Center & Show Desktop Popup (opens on Dock Clock click!).
    /// </summary>
    public class GlassCalendarWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly TextBlock _bigTime, _bigDate, _monthLbl;
        private readonly UniformGrid _daysGrid;
        private readonly DispatcherTimer _clockTimer;
        private readonly CultureInfo _id = new CultureInfo("id-ID");
        private DateTime _viewMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
        private ThemeConfig _cfg;
        public DateTime LastDeactivatedUtc { get; private set; } = DateTime.MinValue;

        public GlassCalendarWindow(ThemeConfig cfg)
        {
            _cfg = cfg;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            GlassUI.ApplyRazorSharpRendering(this);
            Width = 310 + pad * 2;
            Height = 368 + pad * 2;
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 18, hasOuterShadow: true);
            var root = new StackPanel { Margin = new Thickness(16, 15, 16, 14) };

            _bigTime = GlassUI.MakeText("20:00:00", 28, "TextPrimary", FontWeights.Light, "Segoe UI Variable Display, Segoe UI");
            _bigDate = GlassUI.MakeText("Senin, 14 Desember 2026", 11.5, "TextSecondary");
            _bigDate.Margin = new Thickness(0, 2, 0, 12);
            root.Children.Add(_bigTime);
            root.Children.Add(_bigDate);

            var div1 = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 10) };
            div1.SetResourceReference(Border.BackgroundProperty, "Divider");
            root.Children.Add(div1);

            // Month navigation header
            var mNav = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var navBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var prev = GlassUI.MakeGlassCardButton(GlassUI.MakeText("‹", 13, "TextPrimary"), () => { _viewMonth = _viewMonth.AddMonths(-1); RenderCalendar(); }, 7, new Thickness(8, 1, 8, 2));
            var next = GlassUI.MakeGlassCardButton(GlassUI.MakeText("›", 13, "TextPrimary"), () => { _viewMonth = _viewMonth.AddMonths(1); RenderCalendar(); }, 7, new Thickness(8, 1, 8, 2));
            next.Margin = new Thickness(4, 0, 0, 0);
            navBtns.Children.Add(prev);
            navBtns.Children.Add(next);
            DockPanel.SetDock(navBtns, Dock.Right);

            _monthLbl = GlassUI.MakeText("Desember 2026", 12.5, "TextPrimary", FontWeights.SemiBold);
            _monthLbl.VerticalAlignment = VerticalAlignment.Center;
            mNav.Children.Add(navBtns);
            mNav.Children.Add(_monthLbl);
            root.Children.Add(mNav);

            // Weekday header
            var wdGrid = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 4) };
            foreach (var d in new[] { "Min", "Sen", "Sel", "Rab", "Kam", "Jum", "Sab" })
            {
                var wt = GlassUI.MakeText(d, 10, "TextMuted", FontWeights.SemiBold);
                wt.HorizontalAlignment = HorizontalAlignment.Center;
                wdGrid.Children.Add(wt);
            }
            root.Children.Add(wdGrid);

            _daysGrid = new UniformGrid { Columns = 7, Rows = 6, Margin = new Thickness(0, 0, 0, 12) };
            root.Children.Add(_daysGrid);

            var div2 = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 10) };
            div2.SetResourceReference(Border.BackgroundProperty, "Divider");
            root.Children.Add(div2);

            // Quick Actions: Notification Center (Win+N) & Show Desktop (Win+D)
            var actGrid = new Grid();
            actGrid.ColumnDefinitions.Add(new ColumnDefinition());
            actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            actGrid.ColumnDefinitions.Add(new ColumnDefinition());

            var nLbl = GlassUI.MakeText("Notifications (Win+N)", 10.5, "TextPrimary", FontWeights.Medium); nLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var nBtn = GlassUI.MakeGlassCardButton(nLbl, () => { Hide(); NativeWin32.SendWinKeyCombo(0x4E); }, 9, new Thickness(6, 7, 6, 7), accentHighlight: true);
            Grid.SetColumn(nBtn, 0);

            var dLbl = GlassUI.MakeText("Show Desktop", 10.5, "TextPrimary", FontWeights.Medium); dLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var dBtn = GlassUI.MakeGlassCardButton(dLbl, () => { Hide(); NativeWin32.SendWinKeyCombo(0x44); }, 9, new Thickness(6, 7, 6, 7));
            Grid.SetColumn(dBtn, 2);

            actGrid.Children.Add(nBtn);
            actGrid.Children.Add(dBtn);
            root.Children.Add(actGrid);

            _glassCard.CardContent = root;
            Content = _glassCard;
            Deactivated += (s, e) => { LastDeactivatedUtc = DateTime.UtcNow; Hide(); };

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += (s, e) => UpdateLiveClock();
            _clockTimer.Start();
            UpdateLiveClock();
            RenderCalendar();
        }

        private void UpdateLiveClock()
        {
            var now = DateTime.Now;
            _bigTime.Text = now.ToString("HH:mm:ss");
            _bigDate.Text = now.ToString("dddd, d MMMM yyyy", _id);
        }

        private void RenderCalendar()
        {
            _daysGrid.Children.Clear();
            _monthLbl.Text = _viewMonth.ToString("MMMM yyyy", _id);
            DateTime first = new DateTime(_viewMonth.Year, _viewMonth.Month, 1);
            int startDow = (int)first.DayOfWeek;
            int daysInMonth = DateTime.DaysInMonth(_viewMonth.Year, _viewMonth.Month);
            DateTime today = DateTime.Today;

            for (int i = 0; i < 42; i++)
            {
                int dayNum = i - startDow + 1;
                if (dayNum < 1 || dayNum > daysInMonth)
                {
                    _daysGrid.Children.Add(new Border { Height = 28 });
                    continue;
                }
                bool isToday = _viewMonth.Year == today.Year && _viewMonth.Month == today.Month && dayNum == today.Day;
                var txt = GlassUI.MakeText(dayNum.ToString(), 11.5, isToday ? "TextPrimary" : "TextSecondary", isToday ? FontWeights.Bold : FontWeights.Normal);
                txt.HorizontalAlignment = HorizontalAlignment.Center;
                txt.VerticalAlignment = VerticalAlignment.Center;

                var cell = new Border
                {
                    Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Child = txt
                };
                if (isToday)
                {
                    cell.SetResourceReference(Border.BackgroundProperty, "AccentFill");
                    cell.SetResourceReference(Border.BorderBrushProperty, "AccentBorder");
                    cell.BorderThickness = new Thickness(1);
                }
                _daysGrid.Children.Add(cell);
            }
        }

        public void OpenBottomRight(ThemeConfig cfg)
        {
            _cfg = cfg;
            _viewMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            UpdateLiveClock();
            RenderCalendar();

            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Left = sw - (Width - pad) - 16;
            Top = sh - (Height - pad) - 74;

            Show();
            _glassCard.SetCornerRadius(Math.Min(22, cfg.CornerRadius + 2));
            _glassCard.UpdateGlass(this, cfg, tintScale: 1.05, glassOpacity: 0.95);
            GlassUI.AnimatePopupIn(this, 12);
            Activate();
        }
    }

    /// <summary>
    /// Live GPU-accelerated DWM Window Thumbnail Preview on Dock Hover (official Microsoft DwmRegisterThumbnail API!).
    /// </summary>
    public class DockThumbnailPreviewWindow : Window
    {
        private readonly TextBlock _titleTxt, _fallbackTxt;
        private readonly Border _closeBtn;
        private IntPtr _thumbHandle = IntPtr.Zero;
        private DockAppEntry _currentApp;
        private ThemeConfig _cfg;
        private readonly DispatcherTimer _hideDelay;
        public event Action WindowClosedByPreview;

        public DockThumbnailPreviewWindow(ThemeConfig cfg)
        {
            _cfg = cfg;
            NativeWin32.PrepareWin11GlassWindow(this);
            ShowInTaskbar = false;
            Topmost = true;
            Width = 248;
            Height = 166;
            GlassUI.ApplyRazorSharpRendering(this);
            SourceInitialized += (s, e) => NativeWin32.MakeNoActivateToolWindow(this);

            var root = new DockPanel { Margin = new Thickness(10, 8, 10, 10) };

            var hdr = new DockPanel { Margin = new Thickness(2, 0, 0, 6) };
            var xTxt = GlassUI.MakeText("✕", 10.5, "TextSecondary");
            xTxt.HorizontalAlignment = HorizontalAlignment.Center; xTxt.VerticalAlignment = VerticalAlignment.Center;
            _closeBtn = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = xTxt };
            _closeBtn.MouseEnter += (s, e) => { _closeBtn.Background = GlassUI.Brush(Color.FromArgb(215, 232, 65, 66)); xTxt.Foreground = Brushes.White; };
            _closeBtn.MouseLeave += (s, e) => { _closeBtn.Background = Brushes.Transparent; xTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary"); };
            _closeBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            _closeBtn.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                if (_currentApp != null && _currentApp.Hwnd != IntPtr.Zero)
                {
                    NativeWin32.CloseWindowGracefully(_currentApp.Hwnd);
                    HidePreview();
                    WindowClosedByPreview?.Invoke();
                }
            };
            DockPanel.SetDock(_closeBtn, Dock.Right);

            _titleTxt = GlassUI.MakeText("Window", 11.5, "TextPrimary", FontWeights.Medium);
            _titleTxt.TextTrimming = TextTrimming.CharacterEllipsis;
            _titleTxt.VerticalAlignment = VerticalAlignment.Center;
            _titleTxt.Margin = new Thickness(0, 0, 6, 0);
            hdr.Children.Add(_closeBtn);
            hdr.Children.Add(_titleTxt);
            DockPanel.SetDock(hdr, Dock.Top);
            root.Children.Add(hdr);

            _fallbackTxt = GlassUI.MakeText("Minimized — klik untuk buka", 10.5, "TextMuted");
            _fallbackTxt.HorizontalAlignment = HorizontalAlignment.Center;
            _fallbackTxt.VerticalAlignment = VerticalAlignment.Center;
            _fallbackTxt.Visibility = Visibility.Collapsed;
            root.Children.Add(_fallbackTxt);

            Content = root;
            Cursor = Cursors.Hand;

            MouseEnter += (s, e) => _hideDelay.Stop();
            MouseLeave += (s, e) => ScheduleHide();
            MouseLeftButtonUp += (s, e) =>
            {
                if (_currentApp != null) TaskbarSync.ActivateOrLaunch(_currentApp);
                HidePreview();
            };

            _hideDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
            _hideDelay.Tick += (s, e) => { _hideDelay.Stop(); HidePreview(); };
            Closed += (s, e) => UnregisterThumb();
        }

        public void ShowForApp(DockAppEntry app, double iconCenterX, ThemeConfig cfg)
        {
            if (app == null || app.Hwnd == IntPtr.Zero) return;
            _hideDelay.Stop();
            _cfg = cfg;
            _currentApp = app;
            _titleTxt.Text = app.Name;

            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            Left = Math.Max(10, Math.Min(sw - Width - 10, iconCenterX - Width / 2.0));
            Top = sh - Height - 74;

            if (!IsVisible) Show();
            NativeWin32.ApplyWin11HardwareAcrylic(this, !cfg.LightMode, opacityPercent: Math.Max(48, cfg.Opacity));

            UnregisterThumb();

            if (NativeWin32.IsIconic(app.Hwnd))
            {
                _fallbackTxt.Visibility = Visibility.Visible;
                return;
            }

            _fallbackTxt.Visibility = Visibility.Collapsed;
            IntPtr destHwnd = new WindowInteropHelper(this).Handle;
            if (destHwnd != IntPtr.Zero && NativeWin32.DwmRegisterThumbnail(destHwnd, app.Hwnd, out _thumbHandle) == 0 && _thumbHandle != IntPtr.Zero)
            {
                var src = PresentationSource.FromVisual(this);
                double dpiX = src?.CompositionTarget?.TransformToDevice.M11 ?? 1.25;
                double dpiY = src?.CompositionTarget?.TransformToDevice.M22 ?? 1.25;

                int destL = (int)(10 * dpiX);
                int destT = (int)(36 * dpiY);
                int destR = (int)((Width - 10) * dpiX);
                int destB = (int)((Height - 10) * dpiY);

                // Preserve aspect ratio cleanly inside the preview box
                if (NativeWin32.DwmQueryThumbnailSourceSize(_thumbHandle, out var sz) == 0 && sz.x > 0 && sz.y > 0)
                {
                    double boxW = destR - destL;
                    double boxH = destB - destT;
                    double scale = Math.Min(boxW / sz.x, boxH / sz.y);
                    int drawW = (int)(sz.x * scale);
                    int drawH = (int)(sz.y * scale);
                    destL += (int)((boxW - drawW) / 2);
                    destT += (int)((boxH - drawH) / 2);
                    destR = destL + drawW;
                    destB = destT + drawH;
                }

                var props = new NativeWin32.DWM_THUMBNAIL_PROPERTIES
                {
                    dwFlags = NativeWin32.DWM_TNP_RECTDESTINATION | NativeWin32.DWM_TNP_VISIBLE | NativeWin32.DWM_TNP_OPACITY | NativeWin32.DWM_TNP_SOURCECLIENTAREAONLY,
                    rcDestination = new NativeWin32.RECT { Left = destL, Top = destT, Right = destR, Bottom = destB },
                    opacity = 255,
                    fVisible = true,
                    fSourceClientAreaOnly = false
                };
                NativeWin32.DwmUpdateThumbnailProperties(_thumbHandle, ref props);
            }
        }

        public void ScheduleHide()
        {
            _hideDelay.Stop();
            _hideDelay.Start();
        }

        public void HidePreview()
        {
            _hideDelay.Stop();
            UnregisterThumb();
            if (IsVisible) Hide();
        }

        private void UnregisterThumb()
        {
            if (_thumbHandle != IntPtr.Zero)
            {
                try { NativeWin32.DwmUnregisterThumbnail(_thumbHandle); } catch { }
                _thumbHandle = IntPtr.Zero;
            }
        }
    }

    /// <summary>
    /// 100% Optical-Glass Windows 11 Taskbar Jump-List & Win+X Right-Click Menu for Floating Dock icons!
    /// Replaces ugly opaque native ContextMenu with frosted glass Close / Minimize / New Window / Admin / Pin / Unpin / End Task.
    /// </summary>
    public class GlassDockAppMenuWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly StackPanel _list;
        private ThemeConfig _cfg;
        public DateTime LastDeactivatedUtc { get; private set; } = DateTime.MinValue;

        public GlassDockAppMenuWindow(ThemeConfig cfg)
        {
            _cfg = cfg;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            GlassUI.ApplyRazorSharpRendering(this);
            Width = 236 + pad * 2;
            Height = 200 + pad * 2;
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 15, hasOuterShadow: true);
            _list = new StackPanel { Margin = new Thickness(7, 8, 7, 8) };
            _glassCard.CardContent = _list;
            Content = _glassCard;
            Deactivated += (s, e) => { LastDeactivatedUtc = DateTime.UtcNow; Hide(); };
        }

        public void OpenForApp(DockAppEntry app, double anchorCenterX, ThemeConfig cfg, Action onRefreshDock)
        {
            if (app == null) return;
            _cfg = cfg;
            _list.Children.Clear();

            // Header with real HD app icon + name + Running/Pinned badge
            var hdr = new DockPanel { Margin = new Thickness(8, 2, 8, 6) };
            if (app.Icon != null)
            {
                var img = new System.Windows.Controls.Image { Source = app.Icon, Width = 18, Height = 18, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                DockPanel.SetDock(img, Dock.Left);
                hdr.Children.Add(img);
            }
            var badgeTxt = GlassUI.MakeText(app.IsRunning ? "Running" : "Pinned", 9.5, "AccentBrush", FontWeights.SemiBold);
            badgeTxt.VerticalAlignment = VerticalAlignment.Center;
            badgeTxt.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(badgeTxt, Dock.Right);
            hdr.Children.Add(badgeTxt);

            string shortName = app.Name ?? app.ExeName ?? "App";
            if (shortName.Length > 20) shortName = shortName.Substring(0, 19) + "…";
            var nameTxt = GlassUI.MakeText(shortName, 11.5, "TextPrimary", FontWeights.SemiBold);
            nameTxt.VerticalAlignment = VerticalAlignment.Center;
            hdr.Children.Add(nameTxt);
            _list.Children.Add(hdr);
            AddSep();

            if (app.IsRunning)
            {
                bool isMin = NativeWin32.IsIconic(app.Hwnd);
                AddRow(isMin ? "↗  Restore Window" : "—  Minimize / Focus", () => { TaskbarSync.ActivateOrLaunch(app); onRefreshDock?.Invoke(); });
                AddRow("+  New Window", () => TaskbarSync.LaunchNewInstance(app));
            }
            else
            {
                AddRow("▶  Open App", () => TaskbarSync.ActivateOrLaunch(app));
            }

            AddRow("🛡  Run as Administrator", () => TaskbarSync.LaunchAsAdmin(app));

            string exe = TaskbarSync.GetExePath(app);
            if (!string.IsNullOrEmpty(exe))
                AddRow("📁  Open File Location", () => { try { Process.Start("explorer.exe", $"/select,\"{exe}\""); } catch { } });

            AddRow(app.IsPinned ? "✕  Unpin from Taskbar" : "★  Pin to Taskbar", () =>
            {
                TaskbarSync.TogglePinToTaskbar(app);
                onRefreshDock?.Invoke();
            });

            if (app.IsRunning)
            {
                AddSep();
                AddRow("✕  Close Window", () =>
                {
                    NativeWin32.CloseWindowGracefully(app.Hwnd);
                    System.Threading.Tasks.Task.Delay(250).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() => onRefreshDock?.Invoke())));
                }, isDanger: true);

                int pid = TaskbarSync.GetProcessId(app);
                if (pid > 0)
                {
                    AddRow("⚡  End Task (Force)", () =>
                    {
                        try { Process.GetProcessById(pid).Kill(); } catch { }
                        System.Threading.Tasks.Task.Delay(200).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() => onRefreshDock?.Invoke())));
                    }, isDanger: true);
                }
            }

            ShowAtAnchor(anchorCenterX);
        }

        public void OpenForGlassItem(string title, bool isOpen, Action onToggle, Action onClose, double anchorCenterX, ThemeConfig cfg)
        {
            _cfg = cfg;
            _list.Children.Clear();

            var hdr = GlassUI.MakeText(title, 11.5, "TextPrimary", FontWeights.SemiBold);
            hdr.Margin = new Thickness(10, 2, 10, 6);
            _list.Children.Add(hdr);
            AddSep();

            AddRow(isOpen ? "—  Minimize / Focus" : "▶  Open " + title, onToggle);
            if (isOpen && onClose != null)
            {
                AddSep();
                AddRow("✕  Close Window", onClose, isDanger: true);
            }

            ShowAtAnchor(anchorCenterX);
        }

        public void OpenWinXMenu(double anchorCenterX, ThemeConfig cfg, Action onExplorer, Action onTerminal, Action onStudio)
        {
            _cfg = cfg;
            _list.Children.Clear();
            var hdr = GlassUI.MakeText("SYSTEM QUICK MENU (WIN+X)", 9.5, "TextSecondary", FontWeights.SemiBold);
            hdr.Margin = new Thickness(10, 2, 10, 6);
            _list.Children.Add(hdr);
            AddSep();

            AddRow("⚡  Task Manager", () => RunExe("taskmgr.exe"));
            AddRow("⚙  Windows Settings", () => RunExe("ms-settings:"));
            AddRow("📁  Glass File Explorer", onExplorer);
            AddRow(">_  Glass Terminal", onTerminal);
            AddRow("✦  Glass Theme Studio", onStudio);
            AddSep();
            AddRow("▶  Run Dialog (Win+R)", () => NativeWin32.SendWinKeyCombo(0x52));
            AddRow("🖥  Show Desktop (Win+D)", () => NativeWin32.SendWinKeyCombo(0x44));
            AddRow("🔒  Lock PC", () => RunExe("rundll32.exe", "user32.dll,LockWorkStation"));

            ShowAtAnchor(anchorCenterX);
        }

        private void AddRow(string text, Action onClick, bool isDanger = false)
        {
            var lbl = GlassUI.MakeText(text, 11.8, "TextPrimary");
            lbl.VerticalAlignment = VerticalAlignment.Center;
            if (isDanger) lbl.Foreground = GlassUI.Brush(_cfg.LightMode ? Color.FromRgb(185, 28, 28) : Color.FromRgb(248, 113, 113));

            var row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6.5, 10, 6.5), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = lbl };
            row.MouseEnter += (s, e) =>
            {
                if (isDanger) row.Background = GlassUI.Brush(Color.FromArgb(42, 239, 68, 68));
                else row.SetResourceReference(Border.BackgroundProperty, "HoverBg");
            };
            row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonDown += (s, e) => e.Handled = true;
            row.MouseLeftButtonUp += (s, e) => { e.Handled = true; Hide(); onClick?.Invoke(); };
            _list.Children.Add(row);
        }

        private void AddSep()
        {
            var d = new Border { Height = 1, Margin = new Thickness(8, 4, 8, 4) };
            d.SetResourceReference(Border.BackgroundProperty, "Divider");
            _list.Children.Add(d);
        }

        private void ShowAtAnchor(double anchorCenterX)
        {
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            double estH = 26;
            foreach (UIElement ch in _list.Children)
                estH += (ch is Border b && b.Height == 1) ? 9 : 31;

            Height = Math.Max(84, Math.Min(390, estH)) + pad * 2;
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            Left = Math.Max(8 - pad, Math.Min(sw - Width + pad - 8, anchorCenterX - Width / 2.0));
            Top = sh - (Height - pad) - 74;

            Show();
            _glassCard.SetCornerRadius(Math.Min(18, _cfg.CornerRadius));
            _glassCard.UpdateGlass(this, _cfg, tintScale: 1.05, glassOpacity: 0.96);
            GlassUI.AnimatePopupIn(this, 10);
            Activate();
        }

        private static void RunExe(string exe, string args = "")
        {
            try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true }); } catch { }
        }
    }
}
