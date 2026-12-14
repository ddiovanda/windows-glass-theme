using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace GlassSuite
{
    /// <summary>
    /// Refined Optical Frosted Glass Engine (100% Pure C#, Offline, 144Hz).
    /// Tuned for airy, silky, razor-sharp frosted glass matching Chrome HTML v2 1:1.
    /// </summary>
    public static class OpticalBackdrop
    {
        public static BitmapSource BlurredWallpaper { get; private set; }
        public static BitmapSource SharpWallpaper { get; private set; }
        public static ImageBrush MicroNoiseBrush { get; private set; }
        public static string LoadedPath { get; private set; }
        public static int LoadedBlur { get; private set; }

        static OpticalBackdrop()
        {
            MicroNoiseBrush = BuildMicroNoiseBrush();
        }

        private static ImageBrush BuildMicroNoiseBrush()
        {
            const int sz = 128;
            byte[] px = new byte[sz * sz * 4];
            var rng = new Random(1337);
            for (int i = 0; i < px.Length; i += 4)
            {
                byte v = (byte)rng.Next(0, 256);
                px[i] = v; px[i + 1] = v; px[i + 2] = v; px[i + 3] = 255;
            }
            var bs = BitmapSource.Create(sz, sz, 96, 96, PixelFormats.Bgra32, null, px, sz * 4);
            bs.Freeze();
            var br = new ImageBrush(bs)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, sz, sz),
                ViewportUnits = BrushMappingMode.Absolute
            };
            br.Freeze();
            return br;
        }

        public static void PrepareWallpaper(string wallpaperPath, int blurPx = 24)
        {
            if (string.IsNullOrEmpty(wallpaperPath) || !File.Exists(wallpaperPath)) return;
            if (LoadedPath == wallpaperPath && LoadedBlur == blurPx && BlurredWallpaper != null) return;

            try
            {
                const int w = 960;
                const int h = 540;
                int r = Math.Max(3, Math.Min(34, (int)Math.Round(blurPx * 0.62)));

                using var srcImg = new Bitmap(wallpaperPath);
                using var scaled = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(scaled))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    double scale = Math.Max((double)w / srcImg.Width, (double)h / srcImg.Height);
                    int dw = (int)Math.Round(srcImg.Width * scale);
                    int dh = (int)Math.Round(srcImg.Height * scale);
                    g.DrawImage(srcImg, (w - dw) / 2, (h - dh) / 2, dw, dh);
                }

                var rect = new Rectangle(0, 0, w, h);
                var bmpData = scaled.LockBits(rect, ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                int byteCount = Math.Abs(bmpData.Stride) * h;
                byte[] sharpPx = new byte[byteCount];
                byte[] pixels = new byte[byteCount];
                byte[] temp = new byte[byteCount];
                Marshal.Copy(bmpData.Scan0, sharpPx, 0, byteCount);
                Buffer.BlockCopy(sharpPx, 0, pixels, 0, byteCount);
                scaled.UnlockBits(bmpData);

                var sharpBs = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, sharpPx, w * 4);
                sharpBs.Freeze();
                SharpWallpaper = sharpBs;

                // Smooth 3-pass Gaussian blur
                for (int pass = 0; pass < 3; pass++)
                {
                    BoxBlurH(pixels, temp, w, h, r);
                    BoxBlurV(temp, pixels, w, h, r);
                }

                // Refined airy saturation (1.28x) + gentle mist luminance lift for silky frosted clarity
                const float sat = 1.28f;
                for (int i = 0; i < byteCount; i += 4)
                {
                    float b = pixels[i], gr = pixels[i + 1], rd = pixels[i + 2];
                    float lum = 0.2126f * rd + 0.7152f * gr + 0.0722f * b;
                    rd = lum + (rd - lum) * sat + 4f;
                    gr = lum + (gr - lum) * sat + 5f;
                    b = lum + (b - lum) * sat + 7f;
                    pixels[i] = (byte)Math.Max(0, Math.Min(255, (int)b));
                    pixels[i + 1] = (byte)Math.Max(0, Math.Min(255, (int)gr));
                    pixels[i + 2] = (byte)Math.Max(0, Math.Min(255, (int)rd));
                    pixels[i + 3] = 255;
                }

                var bs = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
                bs.Freeze();
                BlurredWallpaper = bs;
                LoadedPath = wallpaperPath;
                LoadedBlur = blurPx;
            }
            catch { }
        }

        private static void BoxBlurH(byte[] src, byte[] dst, int w, int h, int r)
        {
            float inv = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * w * 4;
                float sumB = 0, sumG = 0, sumR = 0;
                for (int x = -r; x <= r; x++)
                {
                    int idx = row + Math.Max(0, Math.Min(w - 1, x)) * 4;
                    sumB += src[idx]; sumG += src[idx + 1]; sumR += src[idx + 2];
                }
                for (int x = 0; x < w; x++)
                {
                    int outIdx = row + x * 4;
                    dst[outIdx] = (byte)(sumB * inv);
                    dst[outIdx + 1] = (byte)(sumG * inv);
                    dst[outIdx + 2] = (byte)(sumR * inv);
                    dst[outIdx + 3] = 255;
                    int rIdx = row + Math.Max(0, x - r) * 4;
                    int aIdx = row + Math.Min(w - 1, x + r + 1) * 4;
                    sumB += src[aIdx] - src[rIdx];
                    sumG += src[aIdx + 1] - src[rIdx + 1];
                    sumR += src[aIdx + 2] - src[rIdx + 2];
                }
            }
        }

        private static void BoxBlurV(byte[] src, byte[] dst, int w, int h, int r)
        {
            float inv = 1f / (2 * r + 1);
            int stride = w * 4;
            for (int x = 0; x < w; x++)
            {
                int col = x * 4;
                float sumB = 0, sumG = 0, sumR = 0;
                for (int y = -r; y <= r; y++)
                {
                    int idx = Math.Max(0, Math.Min(h - 1, y)) * stride + col;
                    sumB += src[idx]; sumG += src[idx + 1]; sumR += src[idx + 2];
                }
                for (int y = 0; y < h; y++)
                {
                    int outIdx = y * stride + col;
                    dst[outIdx] = (byte)(sumB * inv);
                    dst[outIdx + 1] = (byte)(sumG * inv);
                    dst[outIdx + 2] = (byte)(sumR * inv);
                    dst[outIdx + 3] = 255;
                    int rIdx = Math.Max(0, y - r) * stride + col;
                    int aIdx = Math.Min(h - 1, y + r + 1) * stride + col;
                    sumB += src[aIdx] - src[rIdx];
                    sumG += src[aIdx + 1] - src[rIdx + 1];
                    sumR += src[aIdx + 2] - src[rIdx + 2];
                }
            }
        }

        public class OpticalGlassCard : Grid
        {
            public const double ShadowPad = 18;
            private readonly Border _shadowShell;
            private readonly Border _blurLayer;
            private readonly Border _tintLayer;
            private readonly Border _noiseLayer;
            private readonly Border _specularTop;
            private readonly Border _rimBorder;
            private readonly ContentPresenter _contentHost;
            private readonly ImageBrush _blurBrush;
            private double _cornerRadius;

            public UIElement CardContent
            {
                get => _contentHost.Content as UIElement;
                set => _contentHost.Content = value;
            }

            public OpticalGlassCard(double cornerRadius = 16, bool hasOuterShadow = true)
            {
                _cornerRadius = cornerRadius;
                UseLayoutRounding = true;
                SnapsToDevicePixels = true;
                Margin = new Thickness(hasOuterShadow ? ShadowPad : 0);

                _blurBrush = new ImageBrush { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox };
                RenderOptions.SetBitmapScalingMode(_blurBrush, BitmapScalingMode.HighQuality);

                _shadowShell = new Border
                {
                    CornerRadius = new CornerRadius(cornerRadius),
                    Background = GlassUI.Brush(Color.FromArgb(1, 0, 0, 0)),
                    Effect = hasOuterShadow ? new DropShadowEffect
                    {
                        BlurRadius = 28,
                        ShadowDepth = 9,
                        Direction = 270,
                        Opacity = 0.36,
                        Color = Colors.Black
                    } : null
                };

                _blurLayer = new Border { CornerRadius = new CornerRadius(cornerRadius), Background = _blurBrush, Opacity = 0.92 };
                _tintLayer = new Border { CornerRadius = new CornerRadius(cornerRadius) };
                _noiseLayer = new Border { CornerRadius = new CornerRadius(cornerRadius), Background = MicroNoiseBrush, Opacity = 0.03 };

                // Graceful faded horizontal specular sheen (fades smoothly into rounded corners!)
                _specularTop = new Border
                {
                    Height = 1,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(cornerRadius * 0.85, 0.8, cornerRadius * 0.85, 0)
                };

                _rimBorder = new Border { CornerRadius = new CornerRadius(cornerRadius), BorderThickness = new Thickness(1) };
                _contentHost = new ContentPresenter();

                Children.Add(_shadowShell);
                Children.Add(_blurLayer);
                Children.Add(_tintLayer);
                Children.Add(_noiseLayer);
                Children.Add(_specularTop);
                Children.Add(_contentHost);
                Children.Add(_rimBorder);

                _shadowShell.IsHitTestVisible = false;
                _blurLayer.IsHitTestVisible = false;
                _tintLayer.IsHitTestVisible = false;
                _noiseLayer.IsHitTestVisible = false;
                _specularTop.IsHitTestVisible = false;
                _rimBorder.IsHitTestVisible = false;
            }

            public void SetCornerRadius(double r)
            {
                _cornerRadius = r;
                var cr = new CornerRadius(r);
                _shadowShell.CornerRadius = cr;
                _blurLayer.CornerRadius = cr;
                _tintLayer.CornerRadius = cr;
                _noiseLayer.CornerRadius = cr;
                _rimBorder.CornerRadius = cr;
                _specularTop.Margin = new Thickness(r * 0.85, 0.8, r * 0.85, 0);
            }

            public void UpdateGlass(Window owner, ThemeConfig cfg, double tintScale = 1.0, double glassOpacity = 0.93)
            {
                var srcImg = cfg.GlassBlurEnabled ? BlurredWallpaper : SharpWallpaper;
                if (srcImg != null)
                {
                    _blurBrush.ImageSource = srcImg;
                    double sw = Math.Max(1, SystemParameters.PrimaryScreenWidth);
                    double sh = Math.Max(1, SystemParameters.PrimaryScreenHeight);
                    double pad = Margin.Left;
                    double cardX = owner.Left + pad;
                    double cardY = owner.Top + pad;
                    double cardW = Math.Max(10, owner.Width - pad * 2);
                    double cardH = Math.Max(10, owner.Height - pad * 2);

                    double vx = Math.Max(0, Math.Min(0.99, cardX / sw));
                    double vy = Math.Max(0, Math.Min(0.99, cardY / sh));
                    double vw = Math.Max(0.01, Math.Min(1.0 - vx, cardW / sw));
                    double vh = Math.Max(0.01, Math.Min(1.0 - vy, cardH / sh));
                    _blurBrush.Viewbox = new Rect(vx, vy, vw, vh);
                    _blurLayer.Opacity = glassOpacity;
                }

                _noiseLayer.Opacity = Math.Max(0, Math.Min(0.10, cfg.GrainPercent / 100.0));

                // Silky refined CSS tint matching HTML v2 (neutral cool-obsidian dark / luminous pearl light)
                double aPct = Math.Min(0.80, Math.Max(0.14, (cfg.Opacity / 100.0) * tintScale));
                byte a = (byte)Math.Round(aPct * 255);

                if (cfg.LightMode)
                {
                    _tintLayer.Background = GlassUI.Brush(Color.FromArgb(a, 246, 249, 255));
                    _rimBorder.BorderBrush = GlassUI.Brush(Color.FromArgb(170, 255, 255, 255));
                    _specularTop.Background = MakeFadeSpecular(235);
                    if (_shadowShell.Effect is DropShadowEffect dse)
                    {
                        dse.Color = Color.FromRgb(18, 30, 56);
                        dse.Opacity = 0.16;
                    }
                }
                else
                {
                    _tintLayer.Background = GlassUI.Brush(Color.FromArgb(a, 18, 22, 32));
                    _rimBorder.BorderBrush = GlassUI.Brush(Color.FromArgb(46, 255, 255, 255));
                    _specularTop.Background = MakeFadeSpecular(92);
                    if (_shadowShell.Effect is DropShadowEffect dse)
                    {
                        dse.Color = Colors.Black;
                        dse.Opacity = 0.38;
                    }
                }
            }

            private static LinearGradientBrush MakeFadeSpecular(byte peakAlpha)
            {
                var lg = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 0) };
                lg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.0));
                lg.GradientStops.Add(new GradientStop(Color.FromArgb(peakAlpha, 255, 255, 255), 0.18));
                lg.GradientStops.Add(new GradientStop(Color.FromArgb(peakAlpha, 255, 255, 255), 0.82));
                lg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));
                lg.Freeze();
                return lg;
            }
        }
    }
}
