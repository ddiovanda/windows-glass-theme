using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Brushes = System.Windows.Media.Brushes;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;

namespace GlassSuite
{
    /// <summary>
    /// 100% DynamicResource-bound Top Pill, Toast, Presentation Pill & Glass Context Menu.
    /// Zero hardcoded White text — razor-sharp contrast in BOTH Dark and Frosted Mist Light modes!
    /// </summary>
    public class TopStatusPillWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly Ellipse _dot;
        private readonly TextBlock _statusTxt, _dnTxt;
        private ThemeConfig _cfg;

        public TopStatusPillWindow(ThemeConfig cfg, Action onSearch, Action onDayNight, Action onStudio)
        {
            _cfg = cfg;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = false;
            GlassUI.ApplyRazorSharpRendering(this);
            Height = 36 + pad * 2;
            Width = 532 + pad * 2;

            SourceInitialized += (s, e) => NativeWin32.PinWidgetToDesktop(this, false);
            Loaded += (s, e) =>
            {
                NativeWin32.SendToBottom(new WindowInteropHelper(this).Handle);
                PositionTopCenter();
                ApplyTheme(_cfg);
            };
            Activated += (s, e) => NativeWin32.SendToBottom(new WindowInteropHelper(this).Handle);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 18, hasOuterShadow: true);
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };

            _dot = new Ellipse
            {
                Width = 7, Height = 7, Margin = new Thickness(0, 0, 8, 0),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 0, Opacity = 0.75, Color = GlassUI.Hex(cfg.AccentHex) }
            };
            _dot.SetResourceReference(Shape.FillProperty, "AccentBrush");

            var brandTxt = GlassUI.MakeText("Glass Suite", 11.5, "TextPrimary", FontWeights.SemiBold);
            brandTxt.VerticalAlignment = VerticalAlignment.Center;
            _statusTxt = GlassUI.MakeText(" · Win11 26H2 · 144Hz", 11.5, "TextSecondary");
            _statusTxt.VerticalAlignment = VerticalAlignment.Center;
            _statusTxt.Margin = new Thickness(0, 0, 10, 0);

            var searchRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var sLbl = GlassUI.MakeText("Search", 11, "TextPrimary", FontWeights.Medium);
            sLbl.VerticalAlignment = VerticalAlignment.Center;
            sLbl.Margin = new Thickness(0, 0, 5, 0);
            var kbdChip = new Border
            {
                CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1, 5, 1), BorderThickness = new Thickness(1),
                Child = GlassUI.MakeText("Ctrl+Space", 9.5, "TextSecondary", fontFamily: "Cascadia Code, Consolas")
            };
            kbdChip.SetResourceReference(Border.BackgroundProperty, "CardBg");
            kbdChip.SetResourceReference(Border.BorderBrushProperty, "Divider");
            searchRow.Children.Add(sLbl);
            searchRow.Children.Add(kbdChip);

            var searchPill = GlassUI.MakeGlassCardButton(searchRow, onSearch, padding: new Thickness(10, 3, 7, 3), isStadiumPill: true);
            searchPill.Margin = new Thickness(0, 0, 6, 0);

            _dnTxt = GlassUI.MakeText("☾ Night", 11, "TextPrimary", FontWeights.Medium);
            var dnPill = GlassUI.MakeGlassCardButton(_dnTxt, onDayNight, padding: new Thickness(10, 3.5, 10, 3.5), isStadiumPill: true);
            dnPill.Margin = new Thickness(0, 0, 6, 0);

            var studioBtn = GlassUI.MakeGlassCardButton(GlassUI.MakeText("Theme Studio", 11, "TextPrimary", FontWeights.SemiBold), onStudio, padding: new Thickness(11, 3.5, 11, 3.5), accentHighlight: true, isStadiumPill: true);

            row.Children.Add(_dot);
            row.Children.Add(brandTxt);
            row.Children.Add(_statusTxt);
            row.Children.Add(searchPill);
            row.Children.Add(dnPill);
            row.Children.Add(studioBtn);

            _glassCard.CardContent = row;
            Content = _glassCard;
        }

        private void PositionTopCenter()
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Left = (sw - Width) / 2.0;
            Top = 10 - pad;
        }

        public void ApplyTheme(ThemeConfig cfg)
        {
            _cfg = cfg;
            PositionTopCenter();
            _glassCard.UpdateGlass(this, cfg, tintScale: 0.72, glassOpacity: 0.92);
            _dnTxt.Text = cfg.LightMode ? "☀ Day" : "☾ Night";
        }
    }

    public class GlassToastWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly TextBlock _msgTxt;
        private readonly DispatcherTimer _hideTimer;

        public GlassToastWindow(ThemeConfig cfg)
        {
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            IsHitTestVisible = false;
            GlassUI.ApplyRazorSharpRendering(this);
            Height = 36 + pad * 2;
            Width = 370 + pad * 2;
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 18, hasOuterShadow: true);
            _msgTxt = GlassUI.MakeText("", 12, "TextPrimary", FontWeights.Medium);
            _msgTxt.HorizontalAlignment = HorizontalAlignment.Center;
            _msgTxt.VerticalAlignment = VerticalAlignment.Center;
            _msgTxt.Margin = new Thickness(16, 0, 16, 0);
            _glassCard.CardContent = _msgTxt;
            Content = _glassCard;

            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2400) };
            _hideTimer.Tick += (s, e) => { _hideTimer.Stop(); Hide(); };
        }

        public void ShowToast(string msg, ThemeConfig cfg)
        {
            _msgTxt.Text = msg;
            double sw = SystemParameters.PrimaryScreenWidth;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Left = (sw - Width) / 2.0;
            Top = 54 - pad;
            Show();
            _glassCard.UpdateGlass(this, cfg, tintScale: 1.05, glassOpacity: 0.95);
            _hideTimer.Stop();
            _hideTimer.Start();
        }
    }

    public class PresentationExitPill : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;

        public PresentationExitPill(ThemeConfig cfg, Action onExit)
        {
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            GlassUI.ApplyRazorSharpRendering(this);
            Height = 36 + pad * 2;
            Width = 310 + pad * 2;
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 18, hasOuterShadow: true);
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var lbl = GlassUI.MakeText("Presentation Mode Aktif", 11.5, "TextPrimary");
            lbl.VerticalAlignment = VerticalAlignment.Center;
            lbl.Margin = new Thickness(0, 0, 10, 0);
            var exitBtn = GlassUI.MakeGlassCardButton(GlassUI.MakeText("Keluar (Ctrl+Shift+P)", 10.5, "TextPrimary", FontWeights.SemiBold), onExit, padding: new Thickness(11, 3.5, 11, 3.5), accentHighlight: true, isStadiumPill: true);
            row.Children.Add(lbl);
            row.Children.Add(exitBtn);
            _glassCard.CardContent = row;
            Content = _glassCard;
        }

        public void ShowTop(ThemeConfig cfg)
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Left = (sw - Width) / 2.0;
            Top = 10 - pad;
            Show();
            _glassCard.UpdateGlass(this, cfg, tintScale: 1.05, glassOpacity: 0.95);
        }
    }

    public class GlassContextMenuWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly StackPanel _items;

        public GlassContextMenuWindow(
            ThemeConfig cfg,
            Action onLauncher,
            Action onExplorer,
            Action onTerminal,
            Action onNextWp,
            Action onPresentation,
            Action onStudio)
        {
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            GlassUI.ApplyRazorSharpRendering(this);
            Width = 244 + pad * 2;
            Height = 228 + pad * 2;
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 14, hasOuterShadow: true);
            _items = new StackPanel { Margin = new Thickness(7) };

            AddItem("🔍  Glass Launcher", "Ctrl+Space", onLauncher);
            AddItem("📁  Glass File Explorer", "Open", onExplorer);
            AddItem(">_  Glass Terminal", "PS", onTerminal);
            var sep = new Border { Height = 1, Margin = new Thickness(6, 4, 6, 4) };
            sep.SetResourceReference(Border.BackgroundProperty, "Divider");
            _items.Children.Add(sep);
            AddItem("✦  Next Wallpaper + Auto-Tint", "BG", onNextWp);
            AddItem("🖥  Presentation Mode", "Ctrl+Shift+P", onPresentation);
            AddItem("⚙  Glass Theme Studio", "Edit", onStudio);

            _glassCard.CardContent = _items;
            Content = _glassCard;
            Deactivated += (s, e) => Hide();
        }

        private void AddItem(string label, string shortcut, Action onClick)
        {
            var dp = new DockPanel();
            var sc = GlassUI.MakeText(shortcut, 9.5, "TextMuted", fontFamily: "Cascadia Code, Consolas");
            sc.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(sc, Dock.Right);
            var lbl = GlassUI.MakeText(label, 12, "TextPrimary");
            lbl.VerticalAlignment = VerticalAlignment.Center;
            dp.Children.Add(sc);
            dp.Children.Add(lbl);

            var row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 7, 10, 7), Cursor = Cursors.Hand, Child = dp };
            row.MouseEnter += (s, e) => row.SetResourceReference(Border.BackgroundProperty, "HoverBg");
            row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonUp += (s, e) => { Hide(); onClick?.Invoke(); };
            _items.Children.Add(row);
        }

        public void OpenAtCursor(ThemeConfig cfg)
        {
            var pt = System.Windows.Forms.Control.MousePosition;
            var source = PresentationSource.FromVisual(this);
            double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.25;
            double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.25;
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            Left = Math.Min(sw - Width, pt.X / dpiX - 18);
            Top = Math.Min(sh - Height, pt.Y / dpiY - 18);
            Show();
            _glassCard.UpdateGlass(this, cfg, tintScale: 1.05, glassOpacity: 0.95);
            GlassUI.AnimatePopupIn(this, 6);
            Activate();
        }
    }

    /// <summary>
    /// Sleek Optical-Glass Volume & Brightness OSD HUD (appears automatically on keyboard volume/mute changes!).
    /// </summary>
    public class GlassHudWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly Border _iconHost, _barFill;
        private readonly TextBlock _valTxt;
        private readonly DispatcherTimer _hideTimer, _pollTimer;
        private ThemeConfig _cfg;
        private int _lastVol = -1;
        private bool _lastMuted = false;

        public GlassHudWindow(ThemeConfig cfg)
        {
            _cfg = cfg;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            IsHitTestVisible = false;
            GlassUI.ApplyRazorSharpRendering(this);
            Width = 236 + pad * 2;
            Height = 46 + pad * 2;
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 23, hasOuterShadow: true);
            var row = new DockPanel { Margin = new Thickness(16, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };

            _iconHost = new Border { Width = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            DockPanel.SetDock(_iconHost, Dock.Left);

            _valTxt = GlassUI.MakeText("50%", 11.5, "TextPrimary", FontWeights.SemiBold, "Cascadia Code, Consolas");
            _valTxt.Width = 38;
            _valTxt.TextAlignment = TextAlignment.Right;
            _valTxt.VerticalAlignment = VerticalAlignment.Center;
            _valTxt.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(_valTxt, Dock.Right);

            var track = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), VerticalAlignment = VerticalAlignment.Center };
            track.SetResourceReference(Border.BackgroundProperty, "TrackBg");
            _barFill = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left, Width = 60 };
            _barFill.SetResourceReference(Border.BackgroundProperty, "AccentGrad");
            track.Child = _barFill;

            row.Children.Add(_iconHost);
            row.Children.Add(_valTxt);
            row.Children.Add(track);
            _glassCard.CardContent = row;
            Content = _glassCard;

            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            _hideTimer.Tick += (s, e) =>
            {
                _hideTimer.Stop();
                var fade = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(200));
                fade.Completed += (s2, e2) => Hide();
                BeginAnimation(UIElement.OpacityProperty, fade);
            };

            _lastVol = NativeWin32.GetMasterVolumePercent();
            _lastMuted = NativeWin32.IsMasterVolumeMuted();

            _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
            _pollTimer.Tick += (s, e) => PollVolume();
            _pollTimer.Start();
        }

        public void UpdateConfig(ThemeConfig cfg) => _cfg = cfg;

        private void PollVolume()
        {
            if (!_cfg.EnableGlassHud) return;
            try
            {
                int vol = NativeWin32.GetMasterVolumePercent();
                bool muted = NativeWin32.IsMasterVolumeMuted();
                if (vol != _lastVol || muted != _lastMuted)
                {
                    _lastVol = vol;
                    _lastMuted = muted;
                    ShowVolumeHud(vol, muted);
                }
            }
            catch { }
        }

        public void ShowVolumeHud(int pct, bool muted)
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Left = (sw - Width) / 2.0;
            Top = sh - 134 - pad;

            var stroke = GlassUI.TextPrimary(_cfg.LightMode);
            _iconHost.Child = muted ? GlassUI.IconSpeakerMuted(stroke) : GlassUI.IconSpeaker(stroke);
            _valTxt.Text = muted ? "MUTE" : $"{pct}%";
            _barFill.Width = muted ? 0 : Math.Max(4, 126.0 * (pct / 100.0));

            BeginAnimation(UIElement.OpacityProperty, null);
            Opacity = 1;
            if (!IsVisible) { Show(); GlassUI.AnimatePopupIn(this, 8); }
            _glassCard.UpdateGlass(this, _cfg, tintScale: 1.05, glassOpacity: 0.95);
            _hideTimer.Stop();
            _hideTimer.Start();
        }

        public void ShowBrightnessHud(int pct)
        {
            if (!_cfg.EnableGlassHud) return;
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Left = (sw - Width) / 2.0;
            Top = sh - 134 - pad;

            var stroke = GlassUI.TextPrimary(_cfg.LightMode);
            _iconHost.Child = GlassUI.IconSun(stroke);
            _valTxt.Text = $"{pct}%";
            _barFill.Width = Math.Max(4, 126.0 * (pct / 100.0));

            BeginAnimation(UIElement.OpacityProperty, null);
            Opacity = 1;
            if (!IsVisible) { Show(); GlassUI.AnimatePopupIn(this, 8); }
            _glassCard.UpdateGlass(this, _cfg, tintScale: 1.05, glassOpacity: 0.95);
            _hideTimer.Stop();
            _hideTimer.Start();
        }
    }
}
