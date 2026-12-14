using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;

namespace GlassSuite
{
    public abstract class BaseGlassWidget : Window
    {
        protected OpticalBackdrop.OpticalGlassCard GlassCard;
        protected bool InteractiveText;
        protected ThemeConfig LastCfg;
        public event Action<double, double> PositionChanged;
        public event Action RightClicked;

        protected BaseGlassWidget(double cardW, double cardH, double x, double y, bool hasGlassCard = true, bool interactiveText = false)
        {
            InteractiveText = interactiveText;
            double pad = hasGlassCard ? OpticalBackdrop.OpticalGlassCard.ShadowPad : 0;
            Width = cardW + pad * 2;
            Height = cardH + pad * 2;
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            Left = Math.Max(-pad, Math.Min(sw - cardW - pad, x - pad));
            Top = Math.Max(-pad, Math.Min(sh - cardH - pad, y - pad));

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = false;
            GlassUI.ApplyRazorSharpRendering(this);

            if (hasGlassCard)
            {
                GlassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 15, hasOuterShadow: true);
            }

            SourceInitialized += (s, e) => NativeWin32.PinWidgetToDesktop(this, InteractiveText);
            Loaded += (s, e) =>
            {
                NativeWin32.SendToBottom(new WindowInteropHelper(this).Handle);
                if (LastCfg != null) GlassCard?.UpdateGlass(this, LastCfg, tintScale: 0.65, glassOpacity: 0.94);
            };
            Activated += (s, e) => { if (!InteractiveText) NativeWin32.SendToBottom(new WindowInteropHelper(this).Handle); };
            Deactivated += (s, e) => NativeWin32.SendToBottom(new WindowInteropHelper(this).Handle);

            LocationChanged += (s, e) =>
            {
                if (LastCfg != null && GlassCard != null)
                    GlassCard.UpdateGlass(this, LastCfg, tintScale: 0.65, glassOpacity: 0.94);
            };

            MouseLeftButtonDown += (s, e) =>
            {
                // Walk up visual tree so clicking inside QuickNotes TextBox (TextBoxView) NEVER triggers DragMove!
                DependencyObject cur = e.OriginalSource as DependencyObject;
                while (cur != null)
                {
                    if (cur is TextBox) return;
                    cur = VisualTreeHelper.GetParent(cur);
                }
                if (e.Handled || e.ButtonState != MouseButtonState.Pressed) return;
                try
                {
                    DragMove();
                    PositionChanged?.Invoke(Left + pad, Top + pad);
                    NativeWin32.SendToBottom(new WindowInteropHelper(this).Handle);
                }
                catch { }
            };
            MouseRightButtonUp += (s, e) => { e.Handled = true; RightClicked?.Invoke(); };
        }

        public void MoveToCardPos(double x, double y)
        {
            double pad = GlassCard != null ? OpticalBackdrop.OpticalGlassCard.ShadowPad : 0;
            Left = x - pad;
            Top = y - pad;
            if (LastCfg != null && GlassCard != null)
                GlassCard.UpdateGlass(this, LastCfg, tintScale: 0.65, glassOpacity: 0.94);
        }

        public virtual void ApplyTheme(ThemeConfig cfg)
        {
            LastCfg = cfg;
            if (GlassCard != null)
            {
                GlassCard.SetCornerRadius(Math.Max(8, cfg.CornerRadius - 2));
                GlassCard.UpdateGlass(this, cfg, tintScale: 0.65, glassOpacity: 0.94);
            }
        }
    }

    // ==================== 1. HERO TYPOGRAPHY CLOCK WIDGET ====================
    public class ClockWidget : BaseGlassWidget
    {
        private readonly TextBlock _timeTxt, _dateTxt, _modeTxt;
        private readonly DropShadowEffect _shadow;
        private readonly DispatcherTimer _timer;
        private readonly CultureInfo _idCulture = new CultureInfo("id-ID");

        public ClockWidget(ThemeConfig cfg) : base(340, 128, cfg.ClockX, cfg.ClockY, hasGlassCard: false)
        {
            var stack = new StackPanel { Margin = new Thickness(6, 2, 6, 4) };
            _shadow = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 2, Opacity = 0.40, Color = Colors.Black };

            _timeTxt = new TextBlock
            {
                FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"),
                FontSize = 64,
                FontWeight = FontWeights.ExtraLight,
                LineHeight = 66,
                Effect = _shadow
            };

            _dateTxt = new TextBlock
            {
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                FontSize = 14,
                FontWeight = FontWeights.Medium,
                Margin = new Thickness(4, 4, 0, 0),
                Effect = _shadow
            };

            _modeTxt = new TextBlock
            {
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                FontSize = 11.5,
                Margin = new Thickness(4, 2, 0, 0),
                Effect = _shadow
            };

            stack.Children.Add(_timeTxt);
            stack.Children.Add(_dateTxt);
            stack.Children.Add(_modeTxt);
            Content = stack;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (s, e) => UpdateClock();
            _timer.Start();
            UpdateClock();
            ApplyTheme(cfg);
        }

        private void UpdateClock()
        {
            var now = DateTime.Now;
            _timeTxt.Text = now.ToString("HH:mm");
            _dateTxt.Text = now.ToString("dddd, d MMMM", _idCulture);
        }

        public override void ApplyTheme(ThemeConfig cfg)
        {
            base.ApplyTheme(cfg);
            _timeTxt.Foreground = GlassUI.TextPrimary(cfg.LightMode);
            _dateTxt.Foreground = GlassUI.TextSecondary(cfg.LightMode);
            _modeTxt.Foreground = GlassUI.TextMuted(cfg.LightMode);
            _modeTxt.Text = $"{cfg.PresetName} · Optical 3-Tier Depth";
            _shadow.Color = cfg.LightMode ? Colors.White : Colors.Black;
            _shadow.Opacity = cfg.LightMode ? 0.35 : 0.42;
            _shadow.BlurRadius = cfg.LightMode ? 12 : 22;
        }
    }

    // ==================== 2. ASUS TUF A15 TELEMETRY GLASS WIDGET ====================
    public class TelemetryWidget : BaseGlassWidget
    {
        private readonly TextBlock _headerTxt, _badgeTxt;
        private readonly Border _badgePill;
        private readonly TextBlock _cpuLbl, _cpuVal, _gpuLbl, _gpuVal, _ramLbl, _ramVal;
        private readonly Border _cpuBar, _gpuBar, _ramBar;
        private readonly Border _cpuTrack, _gpuTrack, _ramTrack;
        private PerformanceCounter _cpuCounter, _cpuPerfCounter;
        private readonly DispatcherTimer _timer;
        private int _tickCount;
        private string _gpuText = "2% · 46°C";
        private double _gpuPct = 3;

        public TelemetryWidget(ThemeConfig cfg) : base(268, 174, cfg.TeleX, cfg.TeleY, hasGlassCard: true)
        {
            try { _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total"); _cpuCounter.NextValue(); } catch { }
            try { _cpuPerfCounter = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total"); _cpuPerfCounter.NextValue(); } catch { }
            ToolTip = "Double-click untuk buka Task Manager";
            MouseDoubleClick += (s, e) => { try { Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true }); } catch { } };

            var stack = new StackPanel { Margin = new Thickness(16, 14, 16, 14) };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            _headerTxt = new TextBlock { Text = "ASUS TUF A15", FontSize = 10.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };

            _badgeTxt = new TextBlock { Text = "Silent · 144Hz", FontSize = 10, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
            _badgePill = GlassUI.MakeStadiumPill(new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2.5, 8, 2.5), BorderThickness = new Thickness(1), Child = _badgeTxt });
            DockPanel.SetDock(_badgePill, Dock.Right);

            head.Children.Add(_badgePill);
            head.Children.Add(_headerTxt);
            stack.Children.Add(head);

            AddStatRow(stack, "Ryzen 9 8945H", out _cpuLbl, out _cpuVal, out _cpuTrack, out _cpuBar);
            AddStatRow(stack, "RTX 4070 · Glass", out _gpuLbl, out _gpuVal, out _gpuTrack, out _gpuBar);
            AddStatRow(stack, "RAM 32 GB · AC 80%", out _ramLbl, out _ramVal, out _ramTrack, out _ramBar);

            GlassCard.CardContent = stack;
            Content = GlassCard;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _timer.Tick += (s, e) => RefreshStats();
            _timer.Start();
            Loaded += (s, e) => { ApplyTheme(cfg); RefreshStats(); PollNvidiaAsync(); };
            Closed += (s, e) => { _timer.Stop(); _cpuCounter?.Dispose(); _cpuPerfCounter?.Dispose(); };
        }

        private void AddStatRow(StackPanel parent, string label, out TextBlock lbl, out TextBlock val, out Border track, out Border bar)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            lbl = new TextBlock { Text = label, FontSize = 11.5 };
            val = new TextBlock { Text = "--", FontFamily = new FontFamily("Cascadia Code, Consolas"), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(val, Dock.Right);
            dp.Children.Add(val);
            dp.Children.Add(lbl);
            parent.Children.Add(dp);

            track = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Margin = new Thickness(0, 0, 0, 11) };
            bar = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left, Width = 18 };
            track.Child = bar;
            parent.Children.Add(track);
        }

        private void PollNvidiaAsync()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo("nvidia-smi", "--query-gpu=utilization.gpu,temperature.gpu --format=csv,noheader,nounits")
                    {
                        RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                    };
                    using var p = Process.Start(psi);
                    string line = p?.StandardOutput.ReadLine();
                    p?.WaitForExit(1200);
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        var parts = line.Split(',');
                        if (parts.Length >= 2 && double.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Any, CultureInfo.InvariantCulture, out double u)
                            && double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Any, CultureInfo.InvariantCulture, out double t))
                        {
                            _gpuPct = u;
                            _gpuText = $"{(int)Math.Round(u)}% · {(int)Math.Round(t)}°C";
                        }
                    }
                }
                catch { }
            });
        }

        private void RefreshStats()
        {
            try
            {
                _tickCount++;
                if (_tickCount % 3 == 0) PollNvidiaAsync();

                double cpu = _cpuCounter != null ? Math.Min(100, Math.Max(0, _cpuCounter.NextValue())) : 0;
                double perfPct = _cpuPerfCounter != null ? Math.Max(20, Math.Min(160, _cpuPerfCounter.NextValue())) : 90;
                double ghz = 4.0 * (perfPct / 100.0);
                _cpuVal.Text = string.Format(CultureInfo.InvariantCulture, "{0}% · {1:0.0}GHz", (int)Math.Round(cpu), ghz);
                _cpuBar.Width = Math.Max(6, 236.0 * (cpu / 100.0));

                _gpuVal.Text = _gpuText;
                _gpuBar.Width = Math.Max(6, 236.0 * Math.Max(0.04, _gpuPct / 100.0));

                var mem = new NativeWin32.MEMORYSTATUSEX();
                if (NativeWin32.GlobalMemoryStatusEx(mem))
                {
                    double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024 * 1024);
                    _ramVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} GB", usedGb);
                    _ramBar.Width = Math.Max(6, 236.0 * (mem.dwMemoryLoad / 100.0));
                }

                var pwr = SystemInformation.PowerStatus;
                string mode = pwr.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? "AC" : "BAT";
                int batPct = (int)Math.Round(pwr.BatteryLifePercent * 100);
                string rem = "";
                if (mode == "BAT" && pwr.BatteryLifeRemaining > 0)
                {
                    var ts = TimeSpan.FromSeconds(pwr.BatteryLifeRemaining);
                    rem = $" · {(int)ts.TotalHours}j{ts.Minutes:00}m";
                }
                _ramLbl.Text = $"RAM 32 GB · {mode} {batPct}%{rem}";
            }
            catch { }
        }

        public override void ApplyTheme(ThemeConfig cfg)
        {
            base.ApplyTheme(cfg);
            var t1 = GlassUI.TextPrimary(cfg.LightMode);
            var t2 = GlassUI.TextSecondary(cfg.LightMode);
            var tr = GlassUI.Brush(cfg.LightMode ? Color.FromArgb(26, 15, 23, 42) : Color.FromArgb(30, 255, 255, 255));
            var accCol = GlassUI.Hex(cfg.AccentHex);
            var grad = GlassUI.AccentGradient(cfg.AccentHex);

            _headerTxt.Foreground = t2;
            _badgeTxt.Foreground = t1;
            _badgePill.Background = GlassUI.Brush(Color.FromArgb(56, accCol.R, accCol.G, accCol.B));
            _badgePill.BorderBrush = GlassUI.Brush(Color.FromArgb(100, accCol.R, accCol.G, accCol.B));

            _cpuLbl.Foreground = t2; _gpuLbl.Foreground = t2; _ramLbl.Foreground = t2;
            _cpuVal.Foreground = t1; _gpuVal.Foreground = t1; _ramVal.Foreground = t1;
            _cpuTrack.Background = tr; _gpuTrack.Background = tr; _ramTrack.Background = tr;
            _cpuBar.Background = grad; _gpuBar.Background = grad; _ramBar.Background = grad;
        }
    }

    // ==================== 3. NOW PLAYING MEDIA GLASS WIDGET (LIVE WINDOWS SMTC!) ====================
    public class MediaWidget : BaseGlassWidget
    {
        private readonly TextBlock _titleTxt, _subTxt, _statusTxt;
        private readonly Border _albumArt, _playBtn, _prevBtn, _nextBtn;
        private readonly Border[] _eqBars = new Border[4];
        private readonly StackPanel _eqRow;
        private bool _playing = false;
        private bool _hasArt = false;

        public MediaWidget(ThemeConfig cfg) : base(268, 114, cfg.MediaX, cfg.MediaY, hasGlassCard: true)
        {
            var root = new StackPanel { Margin = new Thickness(15, 13, 15, 12) };
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };

            _albumArt = new Border
            {
                Width = 44, Height = 44, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 12, 0),
                ClipToBounds = true,
                Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 4, Direction = 270, Opacity = 0.24, Color = Colors.Black }
            };
            _eqRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < 4; i++)
            {
                var bar = new Border { Width = 3, Height = 5, CornerRadius = new CornerRadius(1.5), Background = Brushes.White, Margin = new Thickness(1.5, 0, 1.5, 0), VerticalAlignment = VerticalAlignment.Bottom };
                _eqBars[i] = bar;
                _eqRow.Children.Add(bar);
            }
            _albumArt.Child = _eqRow;
            DockPanel.SetDock(_albumArt, Dock.Left);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _titleTxt = new TextBlock { Text = "Midnight Glass", FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 180 };
            _subTxt = new TextBlock { Text = "Windows Media Session · Ready", FontSize = 10.5, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 180 };
            info.Children.Add(_titleTxt);
            info.Children.Add(_subTxt);

            top.Children.Add(_albumArt);
            top.Children.Add(info);
            root.Children.Add(top);

            var bottom = new DockPanel();
            _statusTxt = new TextBlock { Text = "SMTC Ready", FontFamily = new FontFamily("Cascadia Code, Consolas"), FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center };
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(btns, Dock.Right);

            _prevBtn = MakeCtrlBtn(GlassUI.IconPrev(Brushes.White), () => NativeWin32.SendMediaKey(NativeWin32.VK_MEDIA_PREV_TRACK));
            _playBtn = MakeCtrlBtn(GlassUI.IconPlay(Brushes.White), () =>
            {
                SetPlayingVisual(!_playing);
                NativeWin32.SendMediaKey(NativeWin32.VK_MEDIA_PLAY_PAUSE);
            });
            _nextBtn = MakeCtrlBtn(GlassUI.IconNext(Brushes.White), () => NativeWin32.SendMediaKey(NativeWin32.VK_MEDIA_NEXT_TRACK));

            btns.Children.Add(_prevBtn);
            btns.Children.Add(_playBtn);
            btns.Children.Add(_nextBtn);
            bottom.Children.Add(btns);
            bottom.Children.Add(_statusTxt);
            root.Children.Add(bottom);

            GlassCard.CardContent = root;
            Content = GlassCard;
            Loaded += (s, e) => ApplyTheme(cfg);
        }

        public void UpdateLiveMedia(LiveMediaState st)
        {
            if (st == null) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _titleTxt.Text = st.Title;
                _titleTxt.ToolTip = st.Title;
                _subTxt.Text = st.Artist;
                _statusTxt.Text = !st.HasSession ? "SMTC Ready" : (st.IsPlaying ? "Now Playing" : "Paused");
                SetPlayingVisual(st.IsPlaying);

                if (!string.IsNullOrEmpty(st.ThumbnailPath) && File.Exists(st.ThumbnailPath))
                {
                    try
                    {
                        byte[] bytes = File.ReadAllBytes(st.ThumbnailPath);
                        using var ms = new MemoryStream(bytes);
                        var bi = new System.Windows.Media.Imaging.BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                        bi.DecodePixelWidth = 96;
                        bi.StreamSource = ms;
                        bi.EndInit();
                        bi.Freeze();
                        _albumArt.Background = new ImageBrush(bi) { Stretch = Stretch.UniformToFill };
                        _eqRow.Opacity = st.IsPlaying ? 0.85 : 0.0;
                        _hasArt = true;
                    }
                    catch { _hasArt = false; }
                }
                else
                {
                    _hasArt = false;
                    _eqRow.Opacity = 1.0;
                    if (LastCfg != null) ApplyFallbackArt(LastCfg);
                }
            }));
        }

        private void SetPlayingVisual(bool playing)
        {
            _playing = playing;
            var fg = GlassUI.TextPrimary(LastCfg?.LightMode ?? false);
            _playBtn.Child = _playing ? GlassUI.IconPause(fg) : GlassUI.IconPlay(fg);

            double[] delays = { 0.0, 0.18, 0.36, 0.12 };
            double[] durs = { 0.55, 0.72, 0.48, 0.65 };
            for (int i = 0; i < 4; i++)
            {
                if (_playing)
                {
                    var anim = new DoubleAnimation(4, 16, TimeSpan.FromSeconds(durs[i]))
                    {
                        AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(delays[i])
                    };
                    _eqBars[i].BeginAnimation(FrameworkElement.HeightProperty, anim);
                }
                else
                {
                    _eqBars[i].BeginAnimation(FrameworkElement.HeightProperty, null);
                    _eqBars[i].Height = 4;
                }
            }
            if (_hasArt) _eqRow.Opacity = _playing ? 0.85 : 0.0;
        }

        private void ApplyFallbackArt(ThemeConfig cfg)
        {
            var acc = GlassUI.Hex(cfg.AccentHex);
            var artGrad = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 1) };
            artGrad.GradientStops.Add(new GradientStop(acc, 0.0));
            artGrad.GradientStops.Add(new GradientStop(Color.FromRgb(167, 139, 250), 0.55));
            artGrad.GradientStops.Add(new GradientStop(Color.FromRgb(56, 189, 248), 1.0));
            _albumArt.Background = artGrad;
        }

        private Border MakeCtrlBtn(UIElement icon, Action onClick)
        {
            var b = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(8), Margin = new Thickness(4, 0, 0, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = icon };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        public override void ApplyTheme(ThemeConfig cfg)
        {
            base.ApplyTheme(cfg);
            var t1 = GlassUI.TextPrimary(cfg.LightMode);
            var t2 = GlassUI.TextSecondary(cfg.LightMode);
            var acc = GlassUI.Hex(cfg.AccentHex);

            if (!_hasArt) ApplyFallbackArt(cfg);

            _titleTxt.Foreground = t1;
            _subTxt.Foreground = t2;
            _statusTxt.Foreground = GlassUI.TextMuted(cfg.LightMode);
            _prevBtn.Child = GlassUI.IconPrev(t1);
            _playBtn.Child = _playing ? GlassUI.IconPause(t1) : GlassUI.IconPlay(t1);
            _nextBtn.Child = GlassUI.IconNext(t1);
            _playBtn.Background = GlassUI.Brush(Color.FromArgb(62, acc.R, acc.G, acc.B));
        }
    }

    // ==================== 4. QUICK NOTES GLASS WIDGET ====================
    public class QuickNotesWidget : BaseGlassWidget
    {
        private readonly TextBlock _headTxt, _hintTxt;
        private readonly Border _innerBox;
        private readonly TextBox _box;
        private readonly DispatcherTimer _saveDebounce;

        public QuickNotesWidget(ThemeConfig cfg) : base(268, 160, cfg.NotesX, cfg.NotesY, hasGlassCard: true, interactiveText: true)
        {
            var dp = new DockPanel { Margin = new Thickness(15, 13, 15, 14) };
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            _headTxt = new TextBlock { Text = "QUICK NOTES", FontSize = 10.5, FontWeight = FontWeights.SemiBold };
            _hintTxt = new TextBlock { Text = "Auto-saved", FontSize = 10, HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(_hintTxt, Dock.Right);
            top.Children.Add(_hintTxt);
            top.Children.Add(_headTxt);
            DockPanel.SetDock(top, Dock.Top);
            dp.Children.Add(top);

            _box = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                FontSize = 11.8,
                Text = ConfigStore.LoadNotes()
            };

            _saveDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _saveDebounce.Tick += (s, e) => { _saveDebounce.Stop(); ConfigStore.SaveNotes(_box.Text); _hintTxt.Text = "Auto-saved"; };
            _box.TextChanged += (s, e) => { _hintTxt.Text = "Saving..."; _saveDebounce.Stop(); _saveDebounce.Start(); };

            _innerBox = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(9, 7, 9, 7), Child = _box };
            dp.Children.Add(_innerBox);

            GlassCard.CardContent = dp;
            Content = GlassCard;
            Loaded += (s, e) => ApplyTheme(cfg);
        }

        public override void ApplyTheme(ThemeConfig cfg)
        {
            base.ApplyTheme(cfg);
            _headTxt.Foreground = GlassUI.TextSecondary(cfg.LightMode);
            _hintTxt.Foreground = GlassUI.TextMuted(cfg.LightMode);
            _box.Foreground = GlassUI.TextPrimary(cfg.LightMode);
            _box.CaretBrush = GlassUI.Brush(GlassUI.Hex(cfg.AccentHex));
            _innerBox.Background = GlassUI.Brush(cfg.LightMode ? Color.FromArgb(102, 255, 255, 255) : Color.FromArgb(14, 255, 255, 255));
            _innerBox.BorderBrush = GlassUI.DividerBrush(cfg.LightMode);
        }
    }
}
