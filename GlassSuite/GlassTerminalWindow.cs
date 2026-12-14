using System;
using System.Diagnostics;
using System.Threading.Tasks;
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
    public class GlassTerminalWindow : Window
    {
        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly TextBox _outputBox, _cmdInput;
        private readonly System.Collections.Generic.List<string> _cmdHistory = new System.Collections.Generic.List<string>();
        private int _histIdx = -1;
        private ThemeConfig _cfg;
        private bool _isMax;
        private Rect _restoreRect;

        public event Action VisibilityToggled;

        public GlassTerminalWindow(ThemeConfig cfg)
        {
            _cfg = cfg;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Title = "Glass PowerShell Terminal";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            GlassUI.ApplyRazorSharpRendering(this);
            Width = 590 + pad * 2;
            Height = 356 + pad * 2;
            Left = 420 - pad;
            Top = 210 - pad;

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: cfg.CornerRadius, hasOuterShadow: true);
            var root = new DockPanel();

            var titlebar = new DockPanel { Height = 38, Margin = new Thickness(12, 0, 10, 0), Background = Brushes.Transparent };
            titlebar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.Handled) return;
                if (e.ClickCount == 2) ToggleMaximize();
                else if (!_isMax && e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { }
            };

            var ctrls = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            ctrls.Children.Add(MakeTermCtrl("–", () => { Hide(); VisibilityToggled?.Invoke(); }, false));
            ctrls.Children.Add(MakeTermCtrl("□", ToggleMaximize, false));
            ctrls.Children.Add(MakeTermCtrl("✕", () => { Hide(); VisibilityToggled?.Invoke(); }, true));
            DockPanel.SetDock(ctrls, Dock.Right);

            var tabTxt = GlassUI.MakeText(">_  PowerShell · Optical Glass", 11.5, "TextPrimary", FontWeights.Medium, "Cascadia Code, Consolas");
            tabTxt.VerticalAlignment = VerticalAlignment.Center;
            var tab = new Border { Height = 26, CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, Child = tabTxt };
            tab.SetResourceReference(Border.BackgroundProperty, "ActiveBg");

            titlebar.Children.Add(ctrls);
            titlebar.Children.Add(tab);
            DockPanel.SetDock(titlebar, Dock.Top);
            root.Children.Add(titlebar);

            var titleDiv = new Border { Height = 1 };
            titleDiv.SetResourceReference(Border.BackgroundProperty, "Divider");
            DockPanel.SetDock(titleDiv, Dock.Top);
            root.Children.Add(titleDiv);

            var inRow = new DockPanel { Height = 38, Margin = new Thickness(14, 0, 14, 0) };
            var promptLbl = GlassUI.MakeText("PS> ", 12, "AccentBrush", FontWeights.SemiBold, "Cascadia Code, Consolas");
            promptLbl.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(promptLbl, Dock.Left);

            _cmdInput = new TextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Cascadia Code, Consolas"), FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _cmdInput.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            _cmdInput.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
            _cmdInput.KeyDown += HandleCommandKey;
            inRow.Children.Add(promptLbl);
            inRow.Children.Add(_cmdInput);
            DockPanel.SetDock(inRow, Dock.Bottom);
            root.Children.Add(inRow);

            var inDiv = new Border { Height = 1 };
            inDiv.SetResourceReference(Border.BackgroundProperty, "Divider");
            DockPanel.SetDock(inDiv, Dock.Bottom);
            root.Children.Add(inDiv);

            _outputBox = new TextBox
            {
                IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Cascadia Code, Consolas"), FontSize = 11.8,
                Padding = new Thickness(16, 12, 14, 10)
            };
            _outputBox.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            root.Children.Add(_outputBox);

            _glassCard.CardContent = root;
            Content = _glassCard;

            LocationChanged += (s, e) => _glassCard.UpdateGlass(this, _cfg, tintScale: 0.94, glassOpacity: 0.94);
            Closing += (s, e) => { e.Cancel = true; Hide(); VisibilityToggled?.Invoke(); };
            Loaded += (s, e) => { ApplyTheme(_cfg); WriteBanner(); _cmdInput.Focus(); };
        }

        private void WriteBanner()
        {
            _outputBox.Text =
                "PS C:\\Users\\diova> glass-suite status --offline\r\n\r\n" +
                "  OS        Windows 11 Home Single Language 26H2 (26300.9818)\r\n" +
                "  Host      ASUS TUF Gaming A15 FA507UI\r\n" +
                "  CPU       AMD Ryzen 9 8945H w/ Radeon 780M\r\n" +
                "  GPU       NVIDIA GeForce RTX 4070 Laptop GPU\r\n" +
                "  Memory    31.3 GB DDR5 · 144 Hz Display\r\n" +
                "  Security  100% Self-Built C# · 0 Third-Party Apps · TCP=0\r\n" +
                $"  Preset    {_cfg.PresetName} · Blur {_cfg.BlurAmount}px · Opacity {_cfg.Opacity}%\r\n\r\n" +
                "Ketik perintah PowerShell di bawah lalu tekan Enter (dir, date, clear, nvidia-smi):\r\n";
        }

        private async void HandleCommandKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up && _cmdHistory.Count > 0)
            {
                _histIdx = Math.Max(0, _histIdx < 0 ? _cmdHistory.Count - 1 : _histIdx - 1);
                _cmdInput.Text = _cmdHistory[_histIdx];
                _cmdInput.CaretIndex = _cmdInput.Text.Length;
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Down && _cmdHistory.Count > 0)
            {
                if (_histIdx >= 0 && _histIdx < _cmdHistory.Count - 1)
                {
                    _histIdx++;
                    _cmdInput.Text = _cmdHistory[_histIdx];
                    _cmdInput.CaretIndex = _cmdInput.Text.Length;
                }
                else { _histIdx = -1; _cmdInput.Text = ""; }
                e.Handled = true;
                return;
            }
            if (e.Key != Key.Enter) return;
            string cmd = (_cmdInput.Text ?? "").Trim();
            _cmdInput.Text = "";
            if (string.IsNullOrEmpty(cmd)) return;

            _cmdHistory.Add(cmd);
            _histIdx = -1;

            if (cmd.Equals("clear", StringComparison.OrdinalIgnoreCase) || cmd.Equals("cls", StringComparison.OrdinalIgnoreCase))
            {
                WriteBanner();
                return;
            }

            _outputBox.AppendText($"\r\nPS> {cmd}\r\n");
            _outputBox.ScrollToEnd();

            try
            {
                string res = await Task.Run(() =>
                {
                    try
                    {
                        var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -Command \"{cmd.Replace("\"", "\\\"")}\"")
                        {
                            RedirectStandardOutput = true, RedirectStandardError = true,
                            UseShellExecute = false, CreateNoWindow = true
                        };
                        using var p = Process.Start(psi);
                        string stdout = p.StandardOutput.ReadToEnd();
                        string stderr = p.StandardError.ReadToEnd();
                        p.WaitForExit(6000);
                        return string.IsNullOrWhiteSpace(stderr) ? stdout : stdout + stderr;
                    }
                    catch (Exception ex) { return "Error: " + ex.Message; }
                });

                _outputBox.AppendText(string.IsNullOrWhiteSpace(res) ? "(ok)\r\n" : res.TrimEnd() + "\r\n");
                _outputBox.ScrollToEnd();
            }
            catch (Exception ex)
            {
                _outputBox.AppendText("Error: " + ex.Message + "\r\n");
            }
        }

        private Border MakeTermCtrl(string glyph, Action onClick, bool isClose)
        {
            var t = GlassUI.MakeText(glyph, 11.5, "TextSecondary");
            t.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
            t.VerticalAlignment = VerticalAlignment.Center;
            var b = new Border { Width = 30, Height = 26, CornerRadius = new CornerRadius(7), Margin = new Thickness(3, 0, 0, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = t };
            b.MouseEnter += (s, e) =>
            {
                if (isClose) { b.Background = GlassUI.Brush(Color.FromArgb(215, 232, 65, 66)); t.Foreground = Brushes.White; }
                else b.SetResourceReference(Border.BackgroundProperty, "HoverBg");
            };
            b.MouseLeave += (s, e) => { b.Background = Brushes.Transparent; t.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary"); };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        private void ToggleMaximize()
        {
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            if (!_isMax)
            {
                _restoreRect = new Rect(Left, Top, Width, Height);
                _isMax = true;
                Left = 10 - pad; Top = 10 - pad;
                Width = SystemParameters.PrimaryScreenWidth - 20 + pad * 2;
                Height = SystemParameters.PrimaryScreenHeight - 84 + pad * 2;
            }
            else
            {
                _isMax = false;
                Left = _restoreRect.X; Top = _restoreRect.Y; Width = _restoreRect.Width; Height = _restoreRect.Height;
            }
            _glassCard.UpdateGlass(this, _cfg, tintScale: 0.94, glassOpacity: 0.94);
        }

        public void ApplyTheme(ThemeConfig cfg)
        {
            _cfg = cfg;
            _glassCard.SetCornerRadius(cfg.CornerRadius);
            _glassCard.UpdateGlass(this, cfg, tintScale: 0.94, glassOpacity: 0.94);
        }
    }
}
