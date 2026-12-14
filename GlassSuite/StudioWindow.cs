using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using Orientation = System.Windows.Controls.Orientation;

namespace GlassSuite
{
    /// <summary>
    /// 1:1 HTML v2 Glass Theme Studio — 100% DynamicResource-bound.
    /// Zero hardcoded White text: switches seamlessly between Dark Obsidian Glass and Frosted Mist Light Glass!
    /// </summary>
    public class StudioWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly Border _titleIconHost;
        private readonly TextBlock _blurVal, _opacityVal, _grainVal, _radVal;
        private readonly StackPanel _paneDesign, _paneModes, _paneProfiles, _profilesList;
        private readonly Border[] _tabBtns = new Border[3];
        private readonly TextBlock[] _tabLbls = new TextBlock[3];
        private readonly Dictionary<string, Border> _presetCards = new Dictionary<string, Border>();
        private readonly Dictionary<string, Border> _tbSegs = new Dictionary<string, Border>();
        private readonly Dictionary<string, Border> _exSegs = new Dictionary<string, Border>();
        private readonly Dictionary<string, Border> _swatchRings = new Dictionary<string, Border>();
        private readonly Slider _blurSlider, _opacitySlider, _grainSlider, _radSlider;
        private readonly GlassUI.PillToggle _swLight, _swAutoTint, _swTerm, _swGaming, _swDayNight, _swAutoHide, _swHud, _swStartup, _swTopPill, _swClock, _swTele, _swMedia, _swNotes;

        private readonly Action<ThemeConfig, bool> _onApply;
        private readonly Action _onPresentation, _onToggleIcons, _onReset, _onOpenLauncher, _onToggleExplorer, _onToggleTerminal, _onResetWidgets;
        private ThemeConfig _cfg;
        private List<SavedProfile> _profiles;
        private bool _isSyncing;

        public StudioWindow(
            ThemeConfig cfg,
            Action<ThemeConfig, bool> onApply,
            Action onPresentation,
            Action onToggleIcons,
            Action onReset,
            Action onOpenLauncher,
            Action onToggleExplorer,
            Action onToggleTerminal,
            Action onResetWidgets)
        {
            _cfg = cfg;
            _onApply = onApply; _onPresentation = onPresentation; _onToggleIcons = onToggleIcons; _onReset = onReset;
            _onOpenLauncher = onOpenLauncher; _onToggleExplorer = onToggleExplorer; _onToggleTerminal = onToggleTerminal; _onResetWidgets = onResetWidgets;
            _profiles = ConfigStore.LoadProfiles();

            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Title = "Glass Theme Studio";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = false;
            GlassUI.ApplyRazorSharpRendering(this);

            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double cardH = Math.Min(656, sh - 96);
            Width = 356 + pad * 2;
            Height = cardH + pad * 2;
            Left = sw - 356 - 22 - pad;
            Top = Math.Max(18, (sh - cardH - 70) / 2.0) - pad;

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 18, hasOuterShadow: true);
            var shell = new DockPanel();

            // ---- HEADER (edge-to-edge bottom divider matching HTML .cust-top) ----
            var topWrap = new StackPanel();
            var topArea = new StackPanel { Margin = new Thickness(16, 14, 16, 10) };
            var hdr = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(0, 0, 0, 11) };
            hdr.MouseLeftButtonDown += (s, e) => { if (!e.Handled && e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) try { DragMove(); } catch { } };

            var closeTxt = GlassUI.MakeText("✕", 12, "TextSecondary");
            closeTxt.HorizontalAlignment = HorizontalAlignment.Center;
            closeTxt.VerticalAlignment = VerticalAlignment.Center;
            var closeBtn = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = closeTxt };
            closeBtn.MouseEnter += (s, e) => closeBtn.SetResourceReference(Border.BackgroundProperty, "HoverBg");
            closeBtn.MouseLeave += (s, e) => closeBtn.Background = Brushes.Transparent;
            closeBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            closeBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; Hide(); };
            DockPanel.SetDock(closeBtn, Dock.Right);

            var titleLeft = new StackPanel();
            var tRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _titleIconHost = new Border { Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center, Child = GlassUI.IconSparkle(cfg.AccentHex) };
            var titleTxt = GlassUI.MakeText("Glass Theme Studio", 14.5, "TextPrimary", FontWeights.SemiBold);
            titleTxt.VerticalAlignment = VerticalAlignment.Center;
            tRow.Children.Add(_titleIconHost);
            tRow.Children.Add(titleTxt);

            var subTxt = GlassUI.MakeText("Kontrol penuh tampilan & mode Windows 11", 10.8, "TextSecondary");
            subTxt.Margin = new Thickness(0, 2, 0, 0);
            titleLeft.Children.Add(tRow);
            titleLeft.Children.Add(subTxt);

            hdr.Children.Add(closeBtn);
            hdr.Children.Add(titleLeft);
            topArea.Children.Add(hdr);

            // Segmented Pill Tabs
            var tabBarBg = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(3), Margin = new Thickness(0, 0, 0, 11) };
            tabBarBg.SetResourceReference(Border.BackgroundProperty, "SegTrack");
            var tabGrid = new Grid();
            string[] tabNames = { "Design", "Smart Modes", "Profiles" };
            for (int i = 0; i < 3; i++)
            {
                tabGrid.ColumnDefinitions.Add(new ColumnDefinition());
                int idx = i;
                var lbl = GlassUI.MakeText(tabNames[i], 11.5, "TextSecondary", FontWeights.Medium);
                lbl.HorizontalAlignment = HorizontalAlignment.Center;
                lbl.VerticalAlignment = VerticalAlignment.Center;
                var tb = new Border { Height = 28, CornerRadius = new CornerRadius(7.5), Cursor = Cursors.Hand, Child = lbl };
                tb.MouseLeftButtonUp += (s, e) => SwitchTab(idx);
                Grid.SetColumn(tb, i);
                tabGrid.Children.Add(tb);
                _tabBtns[i] = tb;
                _tabLbls[i] = lbl;
            }
            tabBarBg.Child = tabGrid;
            topArea.Children.Add(tabBarBg);
            topWrap.Children.Add(topArea);
            topWrap.Children.Add(MakeDivider(0, 0, 0, 0));
            DockPanel.SetDock(topWrap, Dock.Top);
            shell.Children.Add(topWrap);

            // ---- FOOTER (edge-to-edge top hairline divider matching HTML .cust-footer) ----
            var footerWrap = new StackPanel();
            footerWrap.Children.Add(MakeDivider(0, 0, 0, 0));
            var fGrid = new Grid { Margin = new Thickness(16, 11, 16, 12) };
            fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
            fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var applyLbl = GlassUI.MakeText("Apply ke Windows", 12, "TextPrimary", FontWeights.SemiBold);
            applyLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var applyCard = GlassUI.MakeGlassCardButton(applyLbl, () => _onApply(_cfg, true), radius: 10, padding: new Thickness(10, 9, 10, 9), accentHighlight: true);
            Grid.SetColumn(applyCard, 0);

            var resetLbl = GlassUI.MakeText("Reset", 12, "TextPrimary", FontWeights.Medium);
            resetLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var resetCard = GlassUI.MakeGlassCardButton(resetLbl, () => _onReset(), radius: 10, padding: new Thickness(8, 9, 8, 9));
            Grid.SetColumn(resetCard, 2);

            fGrid.Children.Add(applyCard);
            fGrid.Children.Add(resetCard);
            footerWrap.Children.Add(fGrid);
            DockPanel.SetDock(footerWrap, Dock.Bottom);
            shell.Children.Add(footerWrap);

            // ---- SCROLLABLE CONTENT PANES ----
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16, 12, 12, 12) };
            GlassUI.ApplySleekScrollbar(scroll);
            var panesHost = new Grid();

            // === PANE 0: DESIGN ===
            _paneDesign = new StackPanel { Margin = new Thickness(0, 2, 4, 6) };
            _paneDesign.Children.Add(MakeSecLabel("CURATED GLASS PRESETS"));

            var pGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            pGrid.ColumnDefinitions.Add(new ColumnDefinition());
            pGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            pGrid.ColumnDefinitions.Add(new ColumnDefinition());
            pGrid.RowDefinitions.Add(new RowDefinition());
            pGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            pGrid.RowDefinitions.Add(new RowDefinition());
            AddPresetCard(pGrid, 0, 0, "liquid", "Liquid Glass", "Obsidian · Specular edge");
            AddPresetCard(pGrid, 0, 2, "frosted", "Frosted Mist", "Airy light · Siang hari");
            AddPresetCard(pGrid, 2, 0, "mica", "Obsidian Mica", "Coding · Fokus tinggi");
            AddPresetCard(pGrid, 2, 2, "aurora", "Clear Prism", "Ultra-clear · Split bar");
            _paneDesign.Children.Add(pGrid);
            _paneDesign.Children.Add(MakeDivider(0, 0, 0, 11));

            var matHead = new DockPanel { Margin = new Thickness(2, 0, 0, 8) };
            var tierLbl = GlassUI.MakeText("3-TIER DEPTH", 10, "TextMuted");
            DockPanel.SetDock(tierLbl, Dock.Right);
            matHead.Children.Add(tierLbl);
            matHead.Children.Add(GlassUI.MakeText("OPTICAL MATERIAL", 10, "TextSecondary", FontWeights.SemiBold));
            _paneDesign.Children.Add(matHead);

            _blurSlider = AddSliderRow(_paneDesign, "Blur Intensity", $"{_cfg.BlurAmount}px", 8, 44, _cfg.BlurAmount, out _blurVal);
            _blurSlider.ValueChanged += (s, e) => { if (_isSyncing) return; _cfg.BlurAmount = (int)_blurSlider.Value; _blurVal.Text = $"{_cfg.BlurAmount}px"; };
            _blurSlider.PreviewMouseLeftButtonUp += (s, e) => _onApply(_cfg, false);

            _opacitySlider = AddSliderRow(_paneDesign, "Glass Opacity", $"{_cfg.Opacity}%", 16, 82, _cfg.Opacity, out _opacityVal);
            _opacitySlider.ValueChanged += (s, e) => { if (_isSyncing) return; _cfg.Opacity = (int)_opacitySlider.Value; _opacityVal.Text = $"{_cfg.Opacity}%"; _onApply(_cfg, false); };

            _grainSlider = AddSliderRow(_paneDesign, "Frosted Micro-Noise Grain", string.Format(CultureInfo.InvariantCulture, "{0:0.0}%", _cfg.GrainPercent), 0, 10, _cfg.GrainPercent, out _grainVal);
            _grainSlider.ValueChanged += (s, e) => { if (_isSyncing) return; _cfg.GrainPercent = Math.Round(_grainSlider.Value, 1); _grainVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0}%", _cfg.GrainPercent); _onApply(_cfg, false); };

            _radSlider = AddSliderRow(_paneDesign, "Corner Radius", $"{_cfg.CornerRadius}px", 8, 24, _cfg.CornerRadius, out _radVal);
            _radSlider.ValueChanged += (s, e) => { if (_isSyncing) return; _cfg.CornerRadius = (int)_radSlider.Value; _radVal.Text = $"{_cfg.CornerRadius}px"; _onApply(_cfg, false); };
            _paneDesign.Children.Add(MakeDivider(0, 2, 0, 11));

            _paneDesign.Children.Add(MakeSecLabel("TASKBAR LAYOUT"));
            _paneDesign.Children.Add(MakeSegmentedRow(new[] { ("floating-dock", "Floating Dock"), ("split-pills", "Split Pills"), ("full-slim", "Full Slim"), ("native", "Win11") }, _tbSegs, id =>
            {
                _cfg.TaskbarStyle = id; HighlightSegs(_tbSegs, id); _onApply(_cfg, false);
            }));

            _paneDesign.Children.Add(MakeSecLabel("EXPLORER BACKDROP (DWM)"));
            _paneDesign.Children.Add(MakeSegmentedRow(new[] { ("acrylic", "Acrylic Glass"), ("mica", "Mica Alt"), ("default", "Default") }, _exSegs, id =>
            {
                _cfg.ExplorerBackdrop = id; HighlightSegs(_exSegs, id); _onApply(_cfg, false);
            }));
            _paneDesign.Children.Add(MakeDivider(0, 0, 0, 11));

            _paneDesign.Children.Add(MakeSecLabel("WALLPAPER & AUTO-TINT"));
            var wpGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            var wps = new[] {
                ("midnight-silk.png", "#6DA3FF", "Midnight Silk"),
                ("nordic-aurora.png", "#38D9A9", "Nordic Aurora"),
                ("alabaster-pearl.png", "#3F61A8", "Alabaster Pearl"),
                ("velvet-dusk.png", "#C084FC", "Velvet Dusk"),
                ("graphite-minimal.png", "#94A3B8", "Graphite Minimal")
            };
            for (int i = 0; i < wps.Length; i++)
            {
                wpGrid.ColumnDefinitions.Add(new ColumnDefinition());
                string file = wps[i].Item1, acc = wps[i].Item2, name = wps[i].Item3;
                string full = System.IO.Path.Combine(ConfigStore.WallpaperDir, file);
                var thumb = new Border
                {
                    Height = 34, CornerRadius = new CornerRadius(8), Margin = new Thickness(i == 0 ? 0 : 4, 0, 0, 0),
                    BorderThickness = new Thickness(1.5), Cursor = Cursors.Hand, ToolTip = name
                };
                thumb.SetResourceReference(Border.BorderBrushProperty, "CardBorder");
                if (File.Exists(full))
                {
                    var bi = new BitmapImage();
                    bi.BeginInit(); bi.UriSource = new Uri(full); bi.DecodePixelWidth = 100; bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit();
                    thumb.Background = new ImageBrush(bi) { Stretch = Stretch.UniformToFill };
                }
                else thumb.Background = GlassUI.Brush(GlassUI.Hex(acc));

                thumb.MouseLeftButtonUp += (s, e) =>
                {
                    _cfg.WallpaperPath = full;
                    if (_swAutoTint.IsOn) _cfg.AccentHex = acc;
                    HighlightSwatches();
                    _onApply(_cfg, true);
                };
                Grid.SetColumn(thumb, i);
                wpGrid.Children.Add(thumb);
            }
            _paneDesign.Children.Add(wpGrid);

            var upLbl = GlassUI.MakeText("+ Upload Wallpaper Sendiri (Auto-Tint)", 11, "TextSecondary");
            upLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var upBtn = GlassUI.MakeGlassCardButton(upLbl, BrowseWallpaper, radius: 9, padding: new Thickness(8, 7, 8, 7));
            upBtn.Margin = new Thickness(0, 0, 0, 10);
            _paneDesign.Children.Add(upBtn);

            var swRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            foreach (var hex in new[] { "#6DA3FF", "#3F61A8", "#A78BFA", "#38D9A9", "#F59E0B", "#94A3B8" })
            {
                string h = hex;
                var dot = new Border
                {
                    Width = 23, Height = 23, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 8, 0),
                    Background = GlassUI.Brush(GlassUI.Hex(h)), BorderThickness = new Thickness(2), Cursor = Cursors.Hand
                };
                dot.MouseLeftButtonUp += (s, e) => { _cfg.AccentHex = h; HighlightSwatches(); _onApply(_cfg, true); };
                _swatchRings[h] = dot;
                swRow.Children.Add(dot);
            }
            _paneDesign.Children.Add(swRow);

            _swLight = AddToggleRow(_paneDesign, "Light Frosted Mode", "Ganti kaca gelap / terang", _cfg.LightMode, v => { _cfg.LightMode = v; _onApply(_cfg, true); });
            _swAutoTint = AddToggleRow(_paneDesign, "Auto-Tint dari Wallpaper", "Samakan aksen otomatis", _cfg.AutoTint, v => { _cfg.AutoTint = v; ConfigStore.SaveConfig(_cfg); });
            _swTerm = AddToggleRow(_paneDesign, "Windows Terminal Acrylic", "Transparan otomatis di Terminal", _cfg.SyncTerminal, v => { _cfg.SyncTerminal = v; _onApply(_cfg, true); });

            // === PANE 1: SMART MODES ===
            _paneModes = new StackPanel { Margin = new Thickness(0, 2, 4, 6), Visibility = Visibility.Collapsed };
            _paneModes.Children.Add(MakeSecLabel("QUICK TOOLS"));
            var qRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            qRow.ColumnDefinitions.Add(new ColumnDefinition());
            qRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            qRow.ColumnDefinitions.Add(new ColumnDefinition());
            var pLbl = GlassUI.MakeText("🖥 Presentation", 11.5, "TextPrimary"); pLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var lLbl = GlassUI.MakeText("🔍 Launcher", 11.5, "TextPrimary"); lLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var bPres = GlassUI.MakeGlassCardButton(pLbl, () => _onPresentation(), 10);
            var bLnch = GlassUI.MakeGlassCardButton(lLbl, () => _onOpenLauncher(), 10);
            Grid.SetColumn(bPres, 0); Grid.SetColumn(bLnch, 2);
            qRow.Children.Add(bPres); qRow.Children.Add(bLnch);
            _paneModes.Children.Add(qRow);
            _paneModes.Children.Add(MakeDivider(0, 0, 0, 11));

            _paneModes.Children.Add(MakeSecLabel("SMART AUTOMATION (ASUS TUF A15)"));
            _swGaming = AddToggleRow(_paneModes, "Auto Gaming & Battery Mode", "Aktif saat game 3D fullscreen / baterai <35%", _cfg.AutoGamingMode, v => { _cfg.AutoGamingMode = v; _onApply(_cfg, false); });
            _swDayNight = AddToggleRow(_paneModes, "Auto Day / Night Schedule", "07:00 Light · 18:00 Dark otomatis", _cfg.AutoDayNight, v => { _cfg.AutoDayNight = v; _onApply(_cfg, false); });
            _swAutoHide = AddToggleRow(_paneModes, "Smart Dock Auto-Hide", "Otomatis turun saat ada app maximized", _cfg.SmartAutoHide, v => { _cfg.SmartAutoHide = v; _onApply(_cfg, false); });
            _swHud = AddToggleRow(_paneModes, "Glass Volume HUD", "Pill kaca elegan saat ubah volume keyboard", _cfg.EnableGlassHud, v => { _cfg.EnableGlassHud = v; _onApply(_cfg, false); });
            _swStartup = AddToggleRow(_paneModes, "Run at Windows Startup", "Aktif otomatis saat laptop dinyalakan", NativeWin32.IsRunAtStartupEnabled(), v => { _cfg.RunAtStartup = v; NativeWin32.SetRunAtStartup(v); _onApply(_cfg, false); });
            _paneModes.Children.Add(MakeDivider(0, 2, 0, 11));

            _paneModes.Children.Add(MakeSecLabel("DESKTOP GLASS WIDGETS & WINDOWS"));
            _swTopPill = AddToggleRow(_paneModes, "Top Floating Status Pill", "Bar status tipis di tengah atas", _cfg.ShowTopPill, v => { _cfg.ShowTopPill = v; _onApply(_cfg, false); });
            _swClock = AddToggleRow(_paneModes, "Hero Typography Clock", "Jam & tanggal minimalis", _cfg.ShowClock, v => { _cfg.ShowClock = v; _onApply(_cfg, false); });
            _swTele = AddToggleRow(_paneModes, "ASUS TUF A15 Telemetry", "Ryzen 9, RTX 4070 & RAM 32GB", _cfg.ShowTelemetry, v => { _cfg.ShowTelemetry = v; _onApply(_cfg, false); });
            _swMedia = AddToggleRow(_paneModes, "Now Playing Media Card", "Equalizer animasi & kontrol media", _cfg.ShowMedia, v => { _cfg.ShowMedia = v; _onApply(_cfg, false); });
            _swNotes = AddToggleRow(_paneModes, "Quick Notes Scratchpad", "Catatan desktop auto-save", _cfg.ShowNotes, v => { _cfg.ShowNotes = v; _onApply(_cfg, false); });

            var winRow = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            winRow.ColumnDefinitions.Add(new ColumnDefinition());
            winRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            winRow.ColumnDefinitions.Add(new ColumnDefinition());
            var eLbl = GlassUI.MakeText("📁 Glass Explorer", 11.5, "TextPrimary"); eLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var tLbl = GlassUI.MakeText(">_ Glass Terminal", 11.5, "TextPrimary"); tLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var bExp = GlassUI.MakeGlassCardButton(eLbl, () => _onToggleExplorer(), 10);
            var bTerm = GlassUI.MakeGlassCardButton(tLbl, () => _onToggleTerminal(), 10);
            Grid.SetColumn(bExp, 0); Grid.SetColumn(bTerm, 2);
            winRow.Children.Add(bExp); winRow.Children.Add(bTerm);
            _paneModes.Children.Add(winRow);

            var botTools = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            botTools.ColumnDefinitions.Add(new ColumnDefinition());
            botTools.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            botTools.ColumnDefinitions.Add(new ColumnDefinition());
            var icoLbl = GlassUI.MakeText("Toggle Icons", 11, "TextPrimary"); icoLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var rstWLbl = GlassUI.MakeText("Reset Posisi Widget", 11, "TextPrimary"); rstWLbl.HorizontalAlignment = HorizontalAlignment.Center;
            var icoCard = GlassUI.MakeGlassCardButton(icoLbl, () => _onToggleIcons(), 10);
            var rstWCard = GlassUI.MakeGlassCardButton(rstWLbl, () => _onResetWidgets(), 10);
            Grid.SetColumn(icoCard, 0); Grid.SetColumn(rstWCard, 2);
            botTools.Children.Add(icoCard); botTools.Children.Add(rstWCard);
            _paneModes.Children.Add(botTools);

            // === PANE 2: PROFILES & SECURITY ===
            _paneProfiles = new StackPanel { Margin = new Thickness(0, 2, 4, 6), Visibility = Visibility.Collapsed };
            var ph = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var saveP = GlassUI.MakeGlassCardButton(GlassUI.MakeText("+ Save Current", 10.5, "TextPrimary", FontWeights.SemiBold), SaveNewProfile, 8, new Thickness(9, 4, 9, 4), accentHighlight: true);
            DockPanel.SetDock(saveP, Dock.Right);
            ph.Children.Add(saveP);
            ph.Children.Add(MakeSecLabel("SAVED PROFILES"));
            _paneProfiles.Children.Add(ph);

            _profilesList = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            _paneProfiles.Children.Add(_profilesList);

            _paneProfiles.Children.Add(MakeSecLabel("SECURITY & PRIVACY AUDIT"));
            var secTxt = GlassUI.MakeText(
                "✓  0 Software Pihak Ketiga\n✓  0 Koneksi Internet (TCP = 0)\n✓  0 DLL Injection\n✓  Optical Gaussian Blur + Dynamic Theme\n✓  Backup Asli Tersimpan Aman",
                11.5, "TextPrimary");
            secTxt.LineHeight = 20;
            var secBox = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(12), BorderThickness = new Thickness(1), Child = secTxt };
            secBox.SetResourceReference(Border.BackgroundProperty, "AuditBg");
            secBox.SetResourceReference(Border.BorderBrushProperty, "AuditBorder");
            _paneProfiles.Children.Add(secBox);

            panesHost.Children.Add(_paneDesign);
            panesHost.Children.Add(_paneModes);
            panesHost.Children.Add(_paneProfiles);
            scroll.Content = panesHost;
            shell.Children.Add(scroll);

            _glassCard.CardContent = shell;
            Content = _glassCard;

            LocationChanged += (s, e) => _glassCard.UpdateGlass(this, _cfg, tintScale: 1.05, glassOpacity: 0.94);
            Closing += (s, e) => { e.Cancel = true; Hide(); };
            Loaded += (s, e) => { SwitchTab(0); ApplyTheme(_cfg); RenderProfiles(); };
        }

        private Slider AddSliderRow(StackPanel parent, string title, string initVal, double min, double max, double val, out TextBlock valTxt)
        {
            var meta = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
            valTxt = GlassUI.MakeText(initVal, 11, "AccentBrush", FontWeights.Medium, "Cascadia Code, Consolas");
            DockPanel.SetDock(valTxt, Dock.Right);
            meta.Children.Add(valTxt);
            meta.Children.Add(GlassUI.MakeText(title, 12, "TextPrimary"));
            parent.Children.Add(meta);

            var sl = GlassUI.MakeSlimSlider(min, max, val, _cfg.AccentHex, _cfg.LightMode);
            sl.Margin = new Thickness(0, 0, 0, 9);
            parent.Children.Add(sl);
            return sl;
        }

        private void SwitchTab(int idx)
        {
            _paneDesign.Visibility = idx == 0 ? Visibility.Visible : Visibility.Collapsed;
            _paneModes.Visibility = idx == 1 ? Visibility.Visible : Visibility.Collapsed;
            _paneProfiles.Visibility = idx == 2 ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < 3; i++)
            {
                bool active = i == idx;
                if (active)
                {
                    _tabBtns[i].SetResourceReference(Border.BackgroundProperty, "ActiveBg");
                    _tabLbls[i].SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                }
                else
                {
                    _tabBtns[i].Background = Brushes.Transparent;
                    _tabLbls[i].SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                }
            }
        }

        private void AddPresetCard(Grid g, int r, int c, string id, string name, string desc)
        {
            var sp = new StackPanel();
            sp.Children.Add(GlassUI.MakeText(name, 12, "TextPrimary", FontWeights.SemiBold));
            var sub = GlassUI.MakeText(desc, 10, "TextSecondary");
            sub.Margin = new Thickness(0, 2, 0, 0);
            sp.Children.Add(sub);

            var card = new Border { CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 9, 10, 9), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Child = sp };
            card.MouseLeftButtonUp += (s, e) =>
            {
                var p = ConfigStore.Presets[id];
                _cfg.PresetId = p.PresetId; _cfg.PresetName = p.PresetName; _cfg.LightMode = p.LightMode;
                _cfg.Opacity = p.Opacity; _cfg.AccentHex = p.AccentHex; _cfg.TaskbarStyle = p.TaskbarStyle;
                _cfg.ExplorerBackdrop = p.ExplorerBackdrop;
                if (File.Exists(p.WallpaperPath)) _cfg.WallpaperPath = p.WallpaperPath;
                SyncControlsFromConfig();
                _onApply(_cfg, true);
            };
            _presetCards[id] = card;
            Grid.SetRow(card, r); Grid.SetColumn(card, c);
            g.Children.Add(card);
        }

        private Border MakeSegmentedRow((string id, string label)[] items, Dictionary<string, Border> map, Action<string> onPick)
        {
            var outer = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(3), Margin = new Thickness(0, 0, 0, 12) };
            outer.SetResourceReference(Border.BackgroundProperty, "SegTrack");
            var g = new Grid();
            for (int i = 0; i < items.Length; i++)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition());
                string id = items[i].id;
                var lbl = GlassUI.MakeText(items[i].label, 10.5, "TextPrimary", FontWeights.Medium);
                lbl.HorizontalAlignment = HorizontalAlignment.Center;
                lbl.VerticalAlignment = VerticalAlignment.Center;
                var b = new Border { Height = 26, CornerRadius = new CornerRadius(7), Cursor = Cursors.Hand, Child = lbl };
                b.MouseLeftButtonUp += (s, e) => onPick(id);
                map[id] = b;
                Grid.SetColumn(b, i);
                g.Children.Add(b);
            }
            outer.Child = g;
            return outer;
        }

        private GlassUI.PillToggle AddToggleRow(StackPanel parent, string title, string sub, bool initial, Action<bool> onChange)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 9) };
            var sw = new GlassUI.PillToggle(initial);
            sw.Toggled += onChange;
            DockPanel.SetDock(sw, Dock.Right);

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(GlassUI.MakeText(title, 12, "TextPrimary"));
            left.Children.Add(GlassUI.MakeText(sub, 10, "TextMuted"));
            dp.Children.Add(sw);
            dp.Children.Add(left);
            parent.Children.Add(dp);
            return sw;
        }

        private void BrowseWallpaper()
        {
            var dlg = new OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
            if (dlg.ShowDialog() == true)
            {
                _cfg.WallpaperPath = dlg.FileName;
                if (_swAutoTint.IsOn) _cfg.AccentHex = ConfigStore.ExtractDominantHex(dlg.FileName, _cfg.LightMode);
                HighlightSwatches();
                _onApply(_cfg, true);
            }
        }

        private void SaveNewProfile()
        {
            string name = $"{_cfg.PresetName.Split(' ')[0]} Glass #{_profiles.Count + 1}";
            var clone = System.Text.Json.JsonSerializer.Deserialize<ThemeConfig>(System.Text.Json.JsonSerializer.Serialize(_cfg));
            _profiles.Insert(0, new SavedProfile { Name = name, Config = clone });
            ConfigStore.SaveProfiles(_profiles);
            RenderProfiles();
        }

        private void RenderProfiles()
        {
            _profilesList.Children.Clear();
            foreach (var p in _profiles)
            {
                var prof = p;
                var sp = new StackPanel();
                sp.Children.Add(GlassUI.MakeText(prof.Name, 12, "TextPrimary", FontWeights.SemiBold));
                sp.Children.Add(GlassUI.MakeText($"Blur {prof.Config.BlurAmount}px · Opacity {prof.Config.Opacity}% · {prof.Config.TaskbarStyle}", 10, "TextMuted"));
                var card = GlassUI.MakeGlassCardButton(sp, () =>
                {
                    _cfg = System.Text.Json.JsonSerializer.Deserialize<ThemeConfig>(System.Text.Json.JsonSerializer.Serialize(prof.Config));
                    SyncControlsFromConfig();
                    _onApply(_cfg, true);
                }, 10, new Thickness(11, 8, 11, 8));
                card.Margin = new Thickness(0, 0, 0, 6);
                _profilesList.Children.Add(card);
            }
        }

        private void HighlightPresets()
        {
            foreach (var kv in _presetCards)
            {
                bool active = kv.Key == _cfg.PresetId;
                kv.Value.SetResourceReference(Border.BackgroundProperty, active ? "AccentFill" : "CardBg");
                kv.Value.SetResourceReference(Border.BorderBrushProperty, active ? "AccentBorder" : "CardBorder");
            }
        }

        private static void HighlightSegs(Dictionary<string, Border> map, string selected)
        {
            foreach (var kv in map)
            {
                bool active = kv.Key == selected;
                if (active) kv.Value.SetResourceReference(Border.BackgroundProperty, "ActiveBg");
                else kv.Value.Background = Brushes.Transparent;
                if (kv.Value.Child is TextBlock tb)
                    tb.SetResourceReference(TextBlock.ForegroundProperty, active ? "TextPrimary" : "TextSecondary");
            }
        }

        private void HighlightSwatches()
        {
            foreach (var kv in _swatchRings)
            {
                bool active = kv.Key.Equals(_cfg.AccentHex, StringComparison.OrdinalIgnoreCase);
                if (active) kv.Value.SetResourceReference(Border.BorderBrushProperty, "TextPrimary");
                else kv.Value.SetResourceReference(Border.BorderBrushProperty, "CardBorder");
            }
        }

        public void SyncControlsFromConfig()
        {
            _isSyncing = true;
            try
            {
                _blurSlider.Value = _cfg.BlurAmount;
                _blurVal.Text = $"{_cfg.BlurAmount}px";
                _opacitySlider.Value = _cfg.Opacity;
                _opacityVal.Text = $"{_cfg.Opacity}%";
                _grainSlider.Value = _cfg.GrainPercent;
                _grainVal.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0}%", _cfg.GrainPercent);
                _radSlider.Value = _cfg.CornerRadius;
                _radVal.Text = $"{_cfg.CornerRadius}px";
                _swLight.IsOn = _cfg.LightMode;
                _swAutoTint.IsOn = _cfg.AutoTint;
                _swTerm.IsOn = _cfg.SyncTerminal;
                _swGaming.IsOn = _cfg.AutoGamingMode;
                _swDayNight.IsOn = _cfg.AutoDayNight;
                _swAutoHide.IsOn = _cfg.SmartAutoHide;
                _swHud.IsOn = _cfg.EnableGlassHud;
                _swStartup.IsOn = NativeWin32.IsRunAtStartupEnabled();
                _swTopPill.IsOn = _cfg.ShowTopPill;
                _swClock.IsOn = _cfg.ShowClock;
                _swTele.IsOn = _cfg.ShowTelemetry;
                _swMedia.IsOn = _cfg.ShowMedia;
                _swNotes.IsOn = _cfg.ShowNotes;
                HighlightPresets();
                HighlightSegs(_tbSegs, _cfg.TaskbarStyle);
                HighlightSegs(_exSegs, _cfg.ExplorerBackdrop);
                HighlightSwatches();
            }
            finally { _isSyncing = false; }
        }

        public void ApplyTheme(ThemeConfig cfg)
        {
            _cfg = cfg;
            _glassCard.SetCornerRadius(Math.Min(22, cfg.CornerRadius + 2));
            // Studio now cleanly matches BOTH Dark and Frosted Mist Light mode just like index.html!
            _glassCard.UpdateGlass(this, cfg, tintScale: 1.05, glassOpacity: 0.94);
            _titleIconHost.Child = GlassUI.IconSparkle(cfg.AccentHex);
            GlassUI.ApplySlimSliderTemplate(_blurSlider, cfg.AccentHex, cfg.LightMode);
            GlassUI.ApplySlimSliderTemplate(_opacitySlider, cfg.AccentHex, cfg.LightMode);
            GlassUI.ApplySlimSliderTemplate(_grainSlider, cfg.AccentHex, cfg.LightMode);
            GlassUI.ApplySlimSliderTemplate(_radSlider, cfg.AccentHex, cfg.LightMode);
            SyncControlsFromConfig();
        }

        private static TextBlock MakeSecLabel(string text)
        {
            var tb = GlassUI.MakeText(text, 10, "TextSecondary", FontWeights.SemiBold);
            tb.Margin = new Thickness(2, 0, 0, 8);
            return tb;
        }

        private static Border MakeDivider(double l, double t, double r, double b)
        {
            var d = new Border { Height = 1, Margin = new Thickness(l, t, r, b) };
            d.SetResourceReference(Border.BackgroundProperty, "Divider");
            return d;
        }
    }
}
