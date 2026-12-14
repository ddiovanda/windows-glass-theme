using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Path = System.Windows.Shapes.Path;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace GlassSuite
{
    /// <summary>
    /// Exact 1:1 port of index.html CSS Variables into WPF DynamicResource tokens.
    /// Guarantees ZERO white-on-white or contrast clash in both Dark and Frosted Light modes!
    /// </summary>
    public static class GlassUI
    {
        public static Color Hex(string hex, byte a = 255)
        {
            NativeWin32.TryParseHex(hex, out byte r, out byte g, out byte b);
            return Color.FromArgb(a, r, g, b);
        }

        public static SolidColorBrush Brush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static void ApplyRazorSharpRendering(Window w)
        {
            w.UseLayoutRounding = true;
            w.SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(w, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(w, TextRenderingMode.Grayscale);
            RenderOptions.SetBitmapScalingMode(w, BitmapScalingMode.HighQuality);
        }

        /// <summary>
        /// Atomically updates EVERY UI color token across ALL windows (exact match to index.html :root & body.light-glass).
        /// </summary>
        public static void UpdateThemeResources(ThemeConfig cfg)
        {
            var res = Application.Current?.Resources;
            if (res == null) return;

            bool light = cfg.LightMode;
            var acc = Hex(cfg.AccentHex);

            res["TextPrimary"] = Brush(light ? Color.FromArgb(240, 15, 23, 42) : Color.FromArgb(245, 248, 250, 255));
            res["TextSecondary"] = Brush(light ? Color.FromArgb(184, 30, 41, 59) : Color.FromArgb(188, 220, 228, 245));
            res["TextMuted"] = Brush(light ? Color.FromArgb(143, 51, 65, 85) : Color.FromArgb(133, 195, 206, 228));

            res["HoverBg"] = Brush(light ? Color.FromArgb(18, 15, 23, 42) : Color.FromArgb(24, 255, 255, 255));
            res["ActiveBg"] = Brush(light ? Color.FromArgb(30, 15, 23, 42) : Color.FromArgb(38, 255, 255, 255));
            res["Divider"] = Brush(light ? Color.FromArgb(28, 15, 23, 42) : Color.FromArgb(28, 255, 255, 255));
            res["SegTrack"] = Brush(light ? Color.FromArgb(22, 15, 23, 42) : Color.FromArgb(40, 0, 0, 0));
            res["CardBg"] = Brush(light ? Color.FromArgb(92, 255, 255, 255) : Color.FromArgb(12, 255, 255, 255));
            res["CardBorder"] = Brush(light ? Color.FromArgb(34, 15, 23, 42) : Color.FromArgb(30, 255, 255, 255));
            res["InputBg"] = Brush(light ? Color.FromArgb(140, 255, 255, 255) : Color.FromArgb(18, 255, 255, 255));
            res["SidebarBg"] = Brush(light ? Color.FromArgb(56, 255, 255, 255) : Color.FromArgb(22, 0, 0, 0));
            res["TrackBg"] = Brush(light ? Color.FromArgb(32, 15, 23, 42) : Color.FromArgb(32, 255, 255, 255));
            res["ToggleOff"] = Brush(light ? Color.FromArgb(46, 15, 23, 42) : Color.FromArgb(46, 255, 255, 255));
            res["ScrollThumb"] = Brush(light ? Color.FromArgb(52, 15, 23, 42) : Color.FromArgb(48, 255, 255, 255));

            res["AccentBrush"] = Brush(acc);
            res["AccentFill"] = Brush(Color.FromArgb(light ? (byte)54 : (byte)64, acc.R, acc.G, acc.B));
            res["AccentHover"] = Brush(Color.FromArgb(light ? (byte)78 : (byte)92, acc.R, acc.G, acc.B));
            res["AccentBorder"] = Brush(Color.FromArgb(light ? (byte)145 : (byte)155, acc.R, acc.G, acc.B));
            res["AccentGrad"] = AccentGradient(cfg.AccentHex);

            res["AuditBg"] = Brush(light ? Color.FromArgb(36, 21, 128, 61) : Color.FromArgb(28, 74, 222, 128));
            res["AuditBorder"] = Brush(light ? Color.FromArgb(88, 21, 128, 61) : Color.FromArgb(88, 74, 222, 128));
        }

        public static T Dyn<T>(T el, DependencyProperty prop, string resourceKey) where T : FrameworkElement
        {
            el.SetResourceReference(prop, resourceKey);
            return el;
        }

        public static TextBlock MakeText(string text, double size, string colorKey = "TextPrimary", FontWeight? weight = null, string fontFamily = null)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight ?? FontWeights.Normal
            };
            if (!string.IsNullOrEmpty(fontFamily)) tb.FontFamily = new FontFamily(fontFamily);
            tb.SetResourceReference(TextBlock.ForegroundProperty, colorKey);
            return tb;
        }

        public static SolidColorBrush TextPrimary(bool light) =>
            Brush(light ? Color.FromArgb(240, 15, 23, 42) : Color.FromArgb(245, 248, 250, 255));

        public static SolidColorBrush TextSecondary(bool light) =>
            Brush(light ? Color.FromArgb(184, 30, 41, 59) : Color.FromArgb(188, 220, 228, 245));

        public static SolidColorBrush TextMuted(bool light) =>
            Brush(light ? Color.FromArgb(143, 51, 65, 85) : Color.FromArgb(133, 195, 206, 228));

        public static SolidColorBrush DividerBrush(bool light) =>
            Brush(light ? Color.FromArgb(28, 15, 23, 42) : Color.FromArgb(28, 255, 255, 255));

        public static LinearGradientBrush AccentGradient(string accentHex)
        {
            var c = Hex(accentHex);
            var lg = new LinearGradientBrush(c, Color.FromArgb(160, c.R, c.G, c.B), 0);
            lg.Freeze();
            return lg;
        }

        public static void AnimatePopupIn(Window w, double slideY = 10)
        {
            if (w == null) return;
            try
            {
                w.Opacity = 0;
                var fade = new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160))
                {
                    EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                };
                w.BeginAnimation(UIElement.OpacityProperty, fade);

                if (w.Content is FrameworkElement fe)
                {
                    var tt = new TranslateTransform(0, slideY);
                    fe.RenderTransform = tt;
                    var slide = new System.Windows.Media.Animation.DoubleAnimation(slideY, 0, TimeSpan.FromMilliseconds(175))
                    {
                        EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                    };
                    tt.BeginAnimation(TranslateTransform.YProperty, slide);
                }
            }
            catch { w.Opacity = 1; }
        }

        /// <summary>
        /// Forces true CSS border-radius: 999px stadium-pill geometry (flat top/bottom + exact circular ends).
        /// Fixes WPF's CornerRadius(99) oval-distortion bug!
        /// </summary>
        public static Border MakeStadiumPill(Border b)
        {
            b.SizeChanged += (s, e) =>
            {
                double h = b.ActualHeight;
                if (h > 1) b.CornerRadius = new CornerRadius(Math.Floor(h / 2.0));
            };
            return b;
        }

        // ==================== DYNAMIC-THEME ROUNDED GLASS BUTTON ====================
        public static Border MakeGlassCardButton(
            UIElement content,
            Action onClick,
            double radius = 10,
            Thickness? padding = null,
            bool accentHighlight = false,
            bool isStadiumPill = false)
        {
            var card = new Border
            {
                Child = content,
                CornerRadius = new CornerRadius(isStadiumPill ? 11 : radius),
                Padding = padding ?? new Thickness(11, 8, 11, 8),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            if (isStadiumPill) MakeStadiumPill(card);

            string bgKey = accentHighlight ? "AccentFill" : "CardBg";
            string hoverKey = accentHighlight ? "AccentHover" : "HoverBg";
            string borderKey = accentHighlight ? "AccentBorder" : "CardBorder";

            card.SetResourceReference(Border.BackgroundProperty, bgKey);
            card.SetResourceReference(Border.BorderBrushProperty, borderKey);

            card.MouseEnter += (s, e) => card.SetResourceReference(Border.BackgroundProperty, hoverKey);
            card.MouseLeave += (s, e) => card.SetResourceReference(Border.BackgroundProperty, bgKey);
            card.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick?.Invoke(); };
            return card;
        }

        // ==================== DYNAMIC-THEME PILL TOGGLE SWITCH ====================
        public class PillToggle : Grid
        {
            private readonly Border _track;
            private readonly Ellipse _knob;
            private bool _isOn;
            public event Action<bool> Toggled;

            public bool IsOn
            {
                get => _isOn;
                set { _isOn = value; UpdateVisual(); }
            }

            public PillToggle(bool initial)
            {
                Width = 34;
                Height = 19;
                Cursor = Cursors.Hand;
                _isOn = initial;

                _track = new Border { CornerRadius = new CornerRadius(9.5), BorderThickness = new Thickness(1) };
                _knob = new Ellipse
                {
                    Width = 14, Height = 14, Fill = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(2.5, 0, 0, 0)
                };

                Children.Add(_track);
                Children.Add(_knob);
                UpdateVisual();

                MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    _isOn = !_isOn;
                    UpdateVisual();
                    Toggled?.Invoke(_isOn);
                };
            }

            public void UpdateVisual()
            {
                _track.SetResourceReference(Border.BackgroundProperty, _isOn ? "AccentBrush" : "ToggleOff");
                _track.SetResourceReference(Border.BorderBrushProperty, _isOn ? "AccentBorder" : "CardBorder");
                _knob.Margin = _isOn ? new Thickness(17.5, 0, 0, 0) : new Thickness(2.5, 0, 0, 0);
            }
        }

        // ==================== CUSTOM SLIM GLASS SLIDER (DARK & LIGHT AWARE!) ====================
        public static Slider MakeSlimSlider(double min, double max, double val, string accentHex = "#6DA3FF", bool lightMode = false)
        {
            var s = new Slider
            {
                Minimum = min, Maximum = max, Value = val,
                Height = 20, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center
            };
            ApplySlimSliderTemplate(s, accentHex, lightMode);
            return s;
        }

        public static void ApplySlimSliderTemplate(Slider s, string accentHex, bool lightMode = false)
        {
            string acc = accentHex.StartsWith("#") ? accentHex : "#" + accentHex;
            string trackCol = lightMode ? "#2A0F172A" : "#2EFFFFFF";
            string xaml = $@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                 TargetType='Slider'>
  <Grid VerticalAlignment='Center'>
    <Border Height='4' CornerRadius='2' Background='{trackCol}' VerticalAlignment='Center'/>
    <Track x:Name='PART_Track'>
      <Track.DecreaseRepeatButton>
        <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
          <RepeatButton.Template>
            <ControlTemplate TargetType='RepeatButton'>
              <Border Height='4' CornerRadius='2' Background='{acc}' VerticalAlignment='Center'/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.DecreaseRepeatButton>
      <Track.IncreaseRepeatButton>
        <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
          <RepeatButton.Template>
            <ControlTemplate TargetType='RepeatButton'>
              <Border Height='4' Background='Transparent'/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.IncreaseRepeatButton>
      <Track.Thumb>
        <Thumb Width='14' Height='14'>
          <Thumb.Template>
            <ControlTemplate TargetType='Thumb'>
              <Ellipse Width='14' Height='14' Fill='#FFFFFF' Stroke='{acc}' StrokeThickness='2.5'/>
            </ControlTemplate>
          </Thumb.Template>
        </Thumb>
      </Track.Thumb>
    </Track>
  </Grid>
</ControlTemplate>";
            s.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        // ==================== SLEEK 6PX TRANSLUCENT GLASS SCROLLBAR (DARK & LIGHT AWARE) ====================
        public static void ApplySleekScrollbar(ScrollViewer sv)
        {
            const string xaml = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ScrollBar'>
  <Setter Property='Width' Value='6'/>
  <Setter Property='MinWidth' Value='6'/>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Grid Background='Transparent' Margin='2,4,0,4'>
          <Track x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border Background='{DynamicResource ScrollThumb}' CornerRadius='3'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
            sv.Resources.Add(typeof(ScrollBar), (Style)System.Windows.Markup.XamlReader.Parse(xaml));
        }

        // ==================== CRISP VECTOR SVG ICONS ====================
        public static UIElement IconStart(string accentHex)
        {
            var c = Hex(accentHex);
            var g = new Grid { Width = 18, Height = 18 };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2) });
            g.RowDefinitions.Add(new RowDefinition());
            void AddPane(int r, int col, byte a)
            {
                var b = new Border { CornerRadius = new CornerRadius(2), Background = Brush(Color.FromArgb(a, c.R, c.G, c.B)) };
                Grid.SetRow(b, r); Grid.SetColumn(b, col); g.Children.Add(b);
            }
            AddPane(0, 0, 255); AddPane(0, 2, 210); AddPane(2, 0, 210); AddPane(2, 2, 165);
            return g;
        }

        public static UIElement IconSearch(Brush stroke) => MakePath(
            "M11,4 A7,7 0 1,1 4,11 A7,7 0 0,1 11,4 M20,20 L16.2,16.2", stroke, null, 1.9, 18);

        public static UIElement IconFolder()
        {
            var vb = new Viewbox { Width = 19, Height = 19 };
            var c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(new Path
            {
                Data = Geometry.Parse("M3,6.5 A2.5,2.5 0 0,1 5.5,4 H9.2 C9.9,4 10.5,4.3 11,4.8 L12.3,6 H18.5 A2.5,2.5 0 0,1 21,8.5 V17.5 A2.5,2.5 0 0,1 18.5,20 H5.5 A2.5,2.5 0 0,1 3,17.5 Z"),
                Fill = Brush(Color.FromRgb(251, 191, 36))
            });
            c.Children.Add(new Path
            {
                Data = Geometry.Parse("M3,10 H21 V17.5 A2.5,2.5 0 0,1 18.5,20 H5.5 A2.5,2.5 0 0,1 3,17.5 Z"),
                Fill = Brush(Color.FromRgb(245, 158, 11))
            });
            vb.Child = c;
            return vb;
        }

        public static UIElement IconTerminal(string accentHex, Brush stroke)
        {
            var vb = new Viewbox { Width = 18, Height = 18 };
            var c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(new Rectangle
            {
                Width = 18, Height = 15, RadiusX = 3, RadiusY = 3,
                Stroke = stroke, StrokeThickness = 1.6,
                Fill = Brush(Color.FromArgb(24, 128, 128, 128))
            });
            Canvas.SetLeft(c.Children[0], 3); Canvas.SetTop(c.Children[0], 4.5);
            c.Children.Add(new Path
            {
                Data = Geometry.Parse("M7.5,9.5 L10.5,12 L7.5,14.5 M12.5,14.5 H16.5"),
                Stroke = Brush(Hex(accentHex)), StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
            vb.Child = c;
            return vb;
        }

        public static UIElement IconSparkle(string accentHex)
        {
            var c = Hex(accentHex);
            return MakePath("M12,2 L14.2,9.2 L21,12 L14.2,14.8 L12,22 L9.8,14.8 L3,12 L9.8,9.2 Z",
                Brush(c), Brush(Color.FromArgb(75, c.R, c.G, c.B)), 1.6, 18);
        }

        public static UIElement IconWifi(Brush stroke) => MakePath(
            "M4.5,12.2 C8.8,8.4 15.2,8.4 19.5,12.2 M7.8,15.6 C10.2,13.5 13.8,13.5 16.2,15.6 M12,19.2 A0.9,0.9 0 1,1 11.99,19.2",
            stroke, null, 1.8, 15);

        public static UIElement IconChevronUp(Brush stroke) => MakePath(
            "M6.5,15 L12,9.5 L17.5,15",
            stroke, null, 2.0, 14);

        public static UIElement IconSpeaker(Brush stroke) => MakePath(
            "M11,5 L6,9 H2 V15 H6 L11,19 Z M15.2,8.8 C16.8,10.5 16.8,13.5 15.2,15.2",
            stroke, null, 1.8, 15);

        public static UIElement IconSpeakerMuted(Brush stroke) => MakePath(
            "M11,5 L6,9 H2 V15 H6 L11,19 Z M16,9 L22,15 M22,9 L16,15",
            stroke, null, 1.8, 15);

        public static UIElement IconBattery(Brush stroke, double pct, bool charging)
        {
            var vb = new Viewbox { Width = 18, Height = 15 };
            var c = new Canvas { Width = 26, Height = 16 };
            var body = new Rectangle { Width = 20, Height = 11, RadiusX = 2.5, RadiusY = 2.5, Stroke = stroke, StrokeThickness = 1.5 };
            Canvas.SetLeft(body, 1); Canvas.SetTop(body, 2.5);
            c.Children.Add(body);
            var tip = new Rectangle { Width = 2.2, Height = 5, RadiusX = 1, RadiusY = 1, Fill = stroke };
            Canvas.SetLeft(tip, 22); Canvas.SetTop(tip, 5.5);
            c.Children.Add(tip);
            double fillW = Math.Max(2, 15.0 * Math.Max(0, Math.Min(1, pct)));
            Brush fillBr = charging ? Brush(Color.FromRgb(74, 222, 128)) : (pct < 0.2 ? Brush(Color.FromRgb(248, 113, 113)) : stroke);
            var fill = new Rectangle { Width = fillW, Height = 6.2, RadiusX = 1.2, RadiusY = 1.2, Fill = fillBr };
            Canvas.SetLeft(fill, 3.5); Canvas.SetTop(fill, 4.9);
            c.Children.Add(fill);
            vb.Child = c;
            return vb;
        }

        public static UIElement IconPrev(Brush fill) => MakePath("M6,6 H8 V18 H6 Z M9.5,12 L18,18 V6 Z", null, fill, 0, 13);
        public static UIElement IconPause(Brush fill) => MakePath("M6.5,5.5 H10 V18.5 H6.5 Z M14,5.5 H17.5 V18.5 H14 Z", null, fill, 0, 13);
        public static UIElement IconPlay(Brush fill) => MakePath("M7.5,5.5 L18.5,12 L7.5,18.5 Z", null, fill, 0, 13);
        public static UIElement IconNext(Brush fill) => MakePath("M16,6 H18 V18 H16 Z M6,18 L14.5,12 L6,6 Z", null, fill, 0, 13);

        public static UIElement IconBolt(Brush stroke) => MakePath("M13,2 L4,14 H11 L10,22 L20,10 H13 Z", stroke, null, 1.8, 16);
        public static UIElement IconMonitor(Brush stroke) => MakePath("M3,5 H21 V16 H3 Z M8,20 H16 M12,16 V20", stroke, null, 1.7, 16);
        public static UIElement IconContrast(Brush stroke) => MakePath("M12,3 A9,9 0 1,1 11.99,3 M12,3 V21", stroke, null, 1.8, 16);
        public static UIElement IconMoon(Brush stroke) => MakePath("M20,14.5 A8,8 0 1,1 9.5,4 A6.5,6.5 0 0,0 20,14.5 Z", stroke, null, 1.8, 16);
        public static UIElement IconSun(Brush stroke) => MakePath("M12,7 A5,5 0 1,1 11.99,7 M12,2 V4 M12,20 V22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M2,12 H4 M20,12 H22 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9", stroke, null, 1.8, 16);
        public static UIElement IconBluetooth(Brush stroke) => MakePath("M7,7 L17,17 L12,21 V3 L17,7 L7,17", stroke, null, 1.8, 16);
        public static UIElement IconScissors(Brush stroke) => MakePath("M6,6 A2.5,2.5 0 1,1 5.99,6 M6,18 A2.5,2.5 0 1,1 5.99,18 M8,8 L20,17 M20,7 L8,16", stroke, null, 1.7, 16);
        public static UIElement IconHeadphones(Brush stroke) => MakePath("M4,13 A8,8 0 0,1 20,13 V18 A2,2 0 0,1 18,20 H17 V14 H20 M4,13 V18 A2,2 0 0,0 6,20 H7 V14 H4", stroke, null, 1.7, 16);

        public static UIElement MakePath(string data, Brush stroke, Brush fill, double strokeW, double size)
        {
            var vb = new Viewbox { Width = size, Height = size };
            var c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(new Path
            {
                Data = Geometry.Parse(data), Stroke = stroke, Fill = fill, StrokeThickness = strokeW,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
            });
            vb.Child = c;
            return vb;
        }
    }
}
