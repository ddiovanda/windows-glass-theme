using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using TextBox = System.Windows.Controls.TextBox;

namespace GlassSuite
{
    public class LauncherEntry
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Badge { get; set; }
        public Action Execute { get; set; }
    }

    public class LauncherWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly Border _divider;
        private readonly TextBox _queryBox;
        private readonly StackPanel _resultsPanel;
        private readonly TextBlock _footerTxt;
        private readonly List<LauncherEntry> _indexedApps = new List<LauncherEntry>();
        private readonly List<LauncherEntry> _indexedFiles = new List<LauncherEntry>();
        private readonly List<LauncherEntry> _builtInCommands = new List<LauncherEntry>();
        private List<LauncherEntry> _currentItems = new List<LauncherEntry>();
        private int _selectedIndex = 0;
        private ThemeConfig _cfg;
        public DateTime LastDeactivatedUtc { get; private set; } = DateTime.MinValue;

        public LauncherWindow(ThemeConfig cfg, Action<string> onCommand)
        {
            _cfg = cfg;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = 580 + pad * 2;
            Height = 410 + pad * 2;
            ShowInTaskbar = false;
            Topmost = true;
            GlassUI.ApplyRazorSharpRendering(this);
            SourceInitialized += (s, e) => NativeWin32.MakeToolWindow(this);

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: 20, hasOuterShadow: true);

            var root = new DockPanel { Margin = new Thickness(18, 15, 18, 13) };

            var inputRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var iconWrap = new Border { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 12, 0), Child = GlassUI.IconSearch(GlassUI.Brush(GlassUI.Hex(cfg.AccentHex))) };
            DockPanel.SetDock(iconWrap, Dock.Left);

            var escBadge = new Border
            {
                CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 2, 7, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = GlassUI.MakeText("ESC", 10, "TextMuted", fontFamily: "Cascadia Code, Consolas")
            };
            escBadge.SetResourceReference(Border.BackgroundProperty, "CardBg");
            DockPanel.SetDock(escBadge, Dock.Right);

            _queryBox = new TextBox
            {
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                FontSize = 16.5,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _queryBox.TextChanged += (s, e) => { _selectedIndex = 0; RefreshResults(); };
            _queryBox.PreviewKeyDown += HandleKey;

            inputRow.Children.Add(iconWrap);
            inputRow.Children.Add(escBadge);
            inputRow.Children.Add(_queryBox);
            DockPanel.SetDock(inputRow, Dock.Top);
            root.Children.Add(inputRow);

            _divider = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 8) };
            DockPanel.SetDock(_divider, Dock.Top);
            root.Children.Add(_divider);

            _footerTxt = new TextBlock
            {
                Text = "100% Offline Launcher  ·  App, File lokal, Kalkulator, Konversi (100usd / 25c / 10km), atau Tema",
                FontSize = 10.5, Margin = new Thickness(4, 8, 4, 0)
            };
            DockPanel.SetDock(_footerTxt, Dock.Bottom);
            root.Children.Add(_footerTxt);

            var scroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            GlassUI.ApplySleekScrollbar(scroller);
            _resultsPanel = new StackPanel();
            scroller.Content = _resultsPanel;
            root.Children.Add(scroller);

            _glassCard.CardContent = root;
            Content = _glassCard;

            Deactivated += (s, e) => { LastDeactivatedUtc = DateTime.UtcNow; Hide(); };
            BuildCommands(onCommand);
            IndexLocalStartMenu();
            IndexLocalUserFiles();
        }

        private void BuildCommands(Action<string> onCommand)
        {
            _builtInCommands.Add(new LauncherEntry { Title = "Open Glass File Explorer", Subtitle = "Browse & buka file/folder dalam jendela Optical Glass", Badge = "App", Execute = () => onCommand("explorer") });
            _builtInCommands.Add(new LauncherEntry { Title = "Open Glass PowerShell Terminal", Subtitle = "Jalankan perintah PowerShell dalam jendela Optical Glass", Badge = "App", Execute = () => onCommand("terminal") });
            _builtInCommands.Add(new LauncherEntry { Title = "Open Glass Theme Studio", Subtitle = "Atur preset kaca, taskbar, wallpaper & smart modes", Badge = "Studio", Execute = () => onCommand("studio") });
            _builtInCommands.Add(new LauncherEntry { Title = "Clipboard History (Win + V)", Subtitle = "Buka riwayat salinan Windows 11 secara instan", Badge = "Tool", Execute = () => NativeWin32.SendWinKeyCombo(0x56) });
            _builtInCommands.Add(new LauncherEntry { Title = "Screenshot Snip (Win + Shift + S)", Subtitle = "Ambil tangkapan layar cepat", Badge = "Tool", Execute = () => NativeWin32.SendWinKeyCombo(0x53, withShift: true) });
            _builtInCommands.Add(new LauncherEntry { Title = "Notification Center (Win + N)", Subtitle = "Buka notifikasi Windows 11", Badge = "Tool", Execute = () => NativeWin32.SendWinKeyCombo(0x4E) });
            _builtInCommands.Add(new LauncherEntry { Title = "Preset: Liquid Glass (Obsidian)", Subtitle = "Dark frosted glass · Floating Dock", Badge = "Theme", Execute = () => onCommand("preset:liquid") });
            _builtInCommands.Add(new LauncherEntry { Title = "Preset: Frosted Mist (Light)", Subtitle = "Airy light glass untuk siang hari", Badge = "Theme", Execute = () => onCommand("preset:frosted") });
            _builtInCommands.Add(new LauncherEntry { Title = "Preset: Obsidian Mica (Coding)", Subtitle = "Fokus tinggi · Full Slim bar · Mica Explorer", Badge = "Theme", Execute = () => onCommand("preset:mica") });
            _builtInCommands.Add(new LauncherEntry { Title = "Preset: Clear Prism (Aurora)", Subtitle = "Kaca paling bening · Split Pills", Badge = "Theme", Execute = () => onCommand("preset:aurora") });
            _builtInCommands.Add(new LauncherEntry { Title = "Toggle Presentation Mode", Subtitle = "Sembunyikan widget & ikon (Ctrl+Shift+P)", Badge = "Mode", Execute = () => onCommand("presentation") });
            _builtInCommands.Add(new LauncherEntry { Title = "Toggle Desktop Icons", Subtitle = "Tampilkan / sembunyikan ikon desktop", Badge = "Mode", Execute = () => onCommand("icons") });
            _builtInCommands.Add(new LauncherEntry { Title = "Reset ke Windows Standar", Subtitle = "Kembalikan backup wallpaper, warna & taskbar asli", Badge = "Safe", Execute = () => onCommand("reset") });
        }

        private void IndexLocalUserFiles()
        {
            _indexedFiles.Clear();
            var dirs = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };
            foreach (var dir in dirs)
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                string folderTag = Path.GetFileName(dir);
                try
                {
                    foreach (var f in Directory.EnumerateFiles(dir).Take(120))
                    {
                        string pathCopy = f;
                        string name = Path.GetFileName(f);
                        if (name.StartsWith(".") || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                        _indexedFiles.Add(new LauncherEntry
                        {
                            Title = name,
                            Subtitle = $"{folderTag}  ·  {pathCopy}",
                            Badge = "File",
                            Execute = () => { try { Process.Start(new ProcessStartInfo(pathCopy) { UseShellExecute = true }); } catch { } }
                        });
                    }
                }
                catch { }
            }
        }

        private void IndexLocalStartMenu()
        {
            _indexedApps.Clear();
            var dirs = new[] { Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), Environment.GetFolderPath(Environment.SpecialFolder.StartMenu) };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var dir in dirs)
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                try
                {
                    foreach (var lnk in Directory.EnumerateFiles(dir, "*.lnk", SearchOption.AllDirectories))
                    {
                        string name = Path.GetFileNameWithoutExtension(lnk);
                        if (string.IsNullOrWhiteSpace(name) || name.Contains("Uninstall", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!seen.Add(name)) continue;
                        string pathCopy = lnk;
                        _indexedApps.Add(new LauncherEntry
                        {
                            Title = name, Subtitle = "Start Menu App (Lokal)", Badge = "App",
                            Execute = () => { try { Process.Start(new ProcessStartInfo(pathCopy) { UseShellExecute = true }); } catch { } }
                        });
                    }
                }
                catch { }
            }
        }

        public void ToggleCentered()
        {
            bool recentlyClosed = (DateTime.UtcNow - LastDeactivatedUtc).TotalMilliseconds < 320;
            if (IsVisible || recentlyClosed) { Hide(); return; }
            OpenCentered();
        }

        public void OpenCentered()
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            Left = (sw - Width) / 2.0;
            Top = Math.Max(54, sh * 0.14);
            _queryBox.Text = "";
            _selectedIndex = 0;
            Show();
            ApplyTheme(_cfg);
            GlassUI.AnimatePopupIn(this, -10);
            Activate();
            _queryBox.Focus();
        }

        public void ApplyTheme(ThemeConfig cfg)
        {
            _cfg = cfg;
            _glassCard.UpdateGlass(this, cfg, tintScale: 1.05, glassOpacity: 0.94);
            _divider.Background = GlassUI.DividerBrush(cfg.LightMode);
            _queryBox.Foreground = GlassUI.TextPrimary(cfg.LightMode);
            _queryBox.CaretBrush = GlassUI.Brush(GlassUI.Hex(cfg.AccentHex));
            _footerTxt.Foreground = GlassUI.TextMuted(cfg.LightMode);
            RefreshResults();
        }

        private void RefreshResults()
        {
            string q = (_queryBox.Text ?? "").Trim();
            _currentItems = new List<LauncherEntry>();

            if (Regex.IsMatch(q, @"^[0-9+\-*/().\s]+$") && Regex.IsMatch(q, @"[+\-*/]") && Regex.IsMatch(q, @"[0-9]"))
            {
                try
                {
                    var val = new DataTable().Compute(q, null);
                    if (val != null)
                    {
                        string ans = Convert.ToString(val);
                        _currentItems.Add(new LauncherEntry
                        {
                            Title = $"= {ans}",
                            Subtitle = $"Kalkulator Offline ({q}) — Enter untuk salin",
                            Badge = "Calc",
                            Execute = () => { try { System.Windows.Clipboard.SetText(ans); } catch { } }
                        });
                    }
                }
                catch { }
            }

            // Quick Unit & Currency Conversions (100% offline: 100usd, 25c, 77f, 10km, 5kg, 16gb)
            var conv = Regex.Match(q, @"^(\d+(?:\.\d+)?)\s*(usd|idr|c|f|km|mi|kg|lb|mb|gb)$", RegexOptions.IgnoreCase);
            if (conv.Success && double.TryParse(conv.Groups[1].Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double num))
            {
                string unit = conv.Groups[2].Value.ToLowerInvariant();
                string ans = unit switch
                {
                    "usd" => $"Rp {num * 16200:N0}",
                    "idr" => $"${num / 16200:0.00} USD",
                    "c" => $"{num * 9 / 5 + 32:0.1} °F",
                    "f" => $"{(num - 32) * 5 / 9:0.1} °C",
                    "km" => $"{num * 0.621371:0.2} miles",
                    "mi" => $"{num * 1.60934:0.2} km",
                    "kg" => $"{num * 2.20462:0.2} lbs",
                    "lb" => $"{num * 0.453592:0.2} kg",
                    "gb" => $"{num * 1024:N0} MB",
                    "mb" => $"{num / 1024:0.2} GB",
                    _ => ""
                };
                if (!string.IsNullOrEmpty(ans))
                {
                    string copyAns = ans;
                    _currentItems.Add(new LauncherEntry
                    {
                        Title = $"= {ans}",
                        Subtitle = $"Konversi Offline ({q}) — Enter untuk salin",
                        Badge = "Conv",
                        Execute = () => { try { System.Windows.Clipboard.SetText(copyAns); } catch { } }
                    });
                }
            }

            if (string.IsNullOrEmpty(q))
                _currentItems.AddRange(_builtInCommands.Take(6));
            else
            {
                _currentItems.AddRange(_builtInCommands.Where(c => c.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || c.Subtitle.Contains(q, StringComparison.OrdinalIgnoreCase)));
                _currentItems.AddRange(_indexedApps.Where(a => a.Title.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(5));
                if (q.Length >= 2)
                    _currentItems.AddRange(_indexedFiles.Where(f => f.Title.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(5));
            }

            int shown = Math.Min(7, _currentItems.Count);
            if (_selectedIndex >= shown) _selectedIndex = 0;

            _resultsPanel.Children.Clear();
            var t1 = GlassUI.TextPrimary(_cfg.LightMode);
            var t2 = GlassUI.TextSecondary(_cfg.LightMode);
            var accCol = GlassUI.Hex(_cfg.AccentHex);

            for (int i = 0; i < shown; i++)
            {
                int idx = i;
                var item = _currentItems[i];
                bool sel = i == _selectedIndex;

                var row = new DockPanel();
                var badge = new Border
                {
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 2),
                    Background = GlassUI.Brush(Color.FromArgb(44, accCol.R, accCol.G, accCol.B)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = item.Badge, FontSize = 10, Foreground = GlassUI.Brush(accCol), FontWeight = FontWeights.SemiBold }
                };
                DockPanel.SetDock(badge, Dock.Right);

                var left = new StackPanel();
                left.Children.Add(new TextBlock { Text = item.Title, FontSize = 13, FontWeight = FontWeights.Medium, Foreground = t1 });
                left.Children.Add(new TextBlock { Text = item.Subtitle, FontSize = 10.5, Foreground = t2, Margin = new Thickness(0, 1, 0, 0) });
                row.Children.Add(badge);
                row.Children.Add(left);

                var card = new Border
                {
                    CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 2, 0, 2),
                    Background = sel ? GlassUI.Brush(Color.FromArgb(52, accCol.R, accCol.G, accCol.B)) : Brushes.Transparent,
                    BorderBrush = sel ? GlassUI.Brush(Color.FromArgb(115, accCol.R, accCol.G, accCol.B)) : Brushes.Transparent,
                    BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Child = row
                };
                card.MouseEnter += (s, e) => { _selectedIndex = idx; RefreshResults(); };
                card.MouseLeftButtonUp += (s, e) => { _selectedIndex = idx; RunSelected(); };
                _resultsPanel.Children.Add(card);
            }
        }

        private void HandleKey(object sender, KeyEventArgs e)
        {
            int count = Math.Min(7, _currentItems.Count);
            if (e.Key == Key.Escape) { Hide(); e.Handled = true; }
            else if (e.Key == Key.Down && count > 0) { _selectedIndex = (_selectedIndex + 1) % count; RefreshResults(); e.Handled = true; }
            else if (e.Key == Key.Up && count > 0) { _selectedIndex = (_selectedIndex - 1 + count) % count; RefreshResults(); e.Handled = true; }
            else if (e.Key == Key.Enter && count > 0) { RunSelected(); e.Handled = true; }
        }

        private void RunSelected()
        {
            if (_selectedIndex >= 0 && _selectedIndex < _currentItems.Count)
            {
                var act = _currentItems[_selectedIndex].Execute;
                Hide();
                act?.Invoke();
            }
        }
    }
}
