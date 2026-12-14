using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace GlassSuite
{
    public class ThemeConfig
    {
        public string PresetId { get; set; } = "liquid";
        public string PresetName { get; set; } = "Liquid Glass (Obsidian)";
        public bool LightMode { get; set; } = false;
        public int BlurAmount { get; set; } = 24; // 6..44
        public int Opacity { get; set; } = 46; // 18..82
        public double GrainPercent { get; set; } = 3.5; // 0..10
        public int CornerRadius { get; set; } = 16; // 8..24
        public bool GlassBlurEnabled { get; set; } = true;
        public bool ShowTopPill { get; set; } = false;
        public string AccentHex { get; set; } = "#6DA3FF";
        public string TaskbarStyle { get; set; } = "floating-dock"; // floating-dock | split-pills | full-slim | native
        public string ExplorerBackdrop { get; set; } = "acrylic"; // acrylic | mica | default
        public string WallpaperPath { get; set; } = "";
        public bool AutoTint { get; set; } = true;
        public bool ShowClock { get; set; } = true;
        public bool ShowTelemetry { get; set; } = true;
        public bool ShowMedia { get; set; } = true;
        public bool ShowNotes { get; set; } = true;
        public bool AutoGamingMode { get; set; } = true;
        public bool AutoDayNight { get; set; } = false;
        public bool SyncTerminal { get; set; } = true;
        public bool SmartAutoHide { get; set; } = true;
        public bool EnableGlassHud { get; set; } = true;
        public bool RunAtStartup { get; set; } = false;
        public double ClockX { get; set; } = 40;
        public double ClockY { get; set; } = 36;
        public double TeleX { get; set; } = 40;
        public double TeleY { get; set; } = 172;
        public double MediaX { get; set; } = 40;
        public double MediaY { get; set; } = 360;
        public double NotesX { get; set; } = 40;
        public double NotesY { get; set; } = 488;
    }

    public class SavedProfile
    {
        public string Name { get; set; }
        public ThemeConfig Config { get; set; }
    }

    public class OriginalWindowsBackup
    {
        public string SavedAt { get; set; }
        public int AppsUseLightTheme { get; set; }
        public int SystemUsesLightTheme { get; set; }
        public int EnableTransparency { get; set; }
        public int AutoColorization { get; set; }
        public int DwmAccentColor { get; set; }
        public string WallPaper { get; set; }
        public int HideIcons { get; set; }
    }

    public static class ConfigStore
    {
        public static string BaseDir => Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
        public static string WallpaperDir => Path.Combine(BaseDir, "wallpapers");
        public static string ConfigFile => Path.Combine(BaseDir, "glass-config.json");
        public static string ProfilesFile => Path.Combine(BaseDir, "glass-profiles.json");
        public static string NotesFile => Path.Combine(BaseDir, "QuickNotes.txt");
        public static string BackupFile => Path.Combine(BaseDir, "backup", "original-windows-state.json");

        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions { WriteIndented = true };

        public static Dictionary<string, ThemeConfig> Presets => new Dictionary<string, ThemeConfig>
        {
            ["liquid"] = new ThemeConfig
            {
                PresetId = "liquid", PresetName = "Liquid Glass (Obsidian)", LightMode = false,
                Opacity = 46, AccentHex = "#6DA3FF", TaskbarStyle = "floating-dock", ExplorerBackdrop = "acrylic",
                WallpaperPath = Path.Combine(WallpaperDir, "midnight-silk.png")
            },
            ["frosted"] = new ThemeConfig
            {
                PresetId = "frosted", PresetName = "Frosted Mist (Light)", LightMode = true,
                Opacity = 56, AccentHex = "#3F61A8", TaskbarStyle = "floating-dock", ExplorerBackdrop = "acrylic",
                WallpaperPath = Path.Combine(WallpaperDir, "alabaster-pearl.png")
            },
            ["mica"] = new ThemeConfig
            {
                PresetId = "mica", PresetName = "Obsidian Mica (Coding)", LightMode = false,
                Opacity = 68, AccentHex = "#6DA3FF", TaskbarStyle = "full-slim", ExplorerBackdrop = "mica",
                WallpaperPath = Path.Combine(WallpaperDir, "graphite-minimal.png")
            },
            ["aurora"] = new ThemeConfig
            {
                PresetId = "aurora", PresetName = "Clear Prism (Aurora)", LightMode = false,
                Opacity = 28, AccentHex = "#38D9A9", TaskbarStyle = "split-pills", ExplorerBackdrop = "acrylic",
                WallpaperPath = Path.Combine(WallpaperDir, "nordic-aurora.png")
            }
        };

        public static ThemeConfig LoadConfig()
        {
            try
            {
                if (File.Exists(ConfigFile))
                {
                    var c = JsonSerializer.Deserialize<ThemeConfig>(File.ReadAllText(ConfigFile));
                    if (c != null)
                    {
                        if (c.TaskbarStyle == "acrylic" || c.TaskbarStyle == "clear" || c.TaskbarStyle == "obsidian")
                            c.TaskbarStyle = "floating-dock";
                        return c;
                    }
                }
            }
            catch { }
            var def = Presets["liquid"];
            if (!File.Exists(def.WallpaperPath)) def.WallpaperPath = "";
            return def;
        }

        public static void SaveConfig(ThemeConfig cfg)
        {
            try { File.WriteAllText(ConfigFile, JsonSerializer.Serialize(cfg, JsonOpts)); } catch { }
        }

        public static List<SavedProfile> LoadProfiles()
        {
            try
            {
                if (File.Exists(ProfilesFile))
                {
                    var list = JsonSerializer.Deserialize<List<SavedProfile>>(File.ReadAllText(ProfilesFile));
                    if (list != null && list.Count > 0) return list;
                }
            }
            catch { }
            return new List<SavedProfile>
            {
                new SavedProfile { Name = "Liquid Glass Harian", Config = Presets["liquid"] },
                new SavedProfile { Name = "Coding Stealth", Config = Presets["mica"] },
                new SavedProfile { Name = "Siang Minimal Light", Config = Presets["frosted"] },
                new SavedProfile { Name = "Clear Prism Aurora", Config = Presets["aurora"] }
            };
        }

        public static void SaveProfiles(List<SavedProfile> list)
        {
            try { File.WriteAllText(ProfilesFile, JsonSerializer.Serialize(list, JsonOpts)); } catch { }
        }

        public static string LoadNotes()
        {
            try
            {
                if (File.Exists(NotesFile)) return File.ReadAllText(NotesFile);
            }
            catch { }
            return "- Ctrl + Space: Glass Launcher + Kalkulator\r\n- Ctrl + Shift + P: Presentation Mode\r\n- 100% kode buatan sendiri & offline";
        }

        public static void SaveNotes(string text)
        {
            try { File.WriteAllText(NotesFile, text ?? ""); } catch { }
        }

        public static void EnsureBackupSaved()
        {
            if (File.Exists(BackupFile)) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BackupFile));
                var b = new OriginalWindowsBackup { SavedAt = DateTime.Now.ToString("o") };
                using (var pers = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    b.AppsUseLightTheme = Convert.ToInt32(pers?.GetValue("AppsUseLightTheme", 0) ?? 0);
                    b.SystemUsesLightTheme = Convert.ToInt32(pers?.GetValue("SystemUsesLightTheme", 0) ?? 0);
                    b.EnableTransparency = Convert.ToInt32(pers?.GetValue("EnableTransparency", 1) ?? 1);
                }
                using (var desk = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                {
                    b.WallPaper = Convert.ToString(desk?.GetValue("WallPaper", "") ?? "");
                    b.AutoColorization = Convert.ToInt32(desk?.GetValue("AutoColorization", 0) ?? 0);
                }
                using (var dwm = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\DWM"))
                {
                    b.DwmAccentColor = Convert.ToInt32(dwm?.GetValue("AccentColor", 0) ?? 0);
                }
                b.HideIcons = NativeWin32.AreDesktopIconsHidden() ? 1 : 0;
                File.WriteAllText(BackupFile, JsonSerializer.Serialize(b, JsonOpts));
            }
            catch { }
        }

        public static void RestoreOriginalWindows()
        {
            try
            {
                if (!File.Exists(BackupFile)) return;
                var b = JsonSerializer.Deserialize<OriginalWindowsBackup>(File.ReadAllText(BackupFile));
                if (b == null) return;
                using (var pers = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize", true))
                {
                    pers?.SetValue("AppsUseLightTheme", b.AppsUseLightTheme, RegistryValueKind.DWord);
                    pers?.SetValue("SystemUsesLightTheme", b.SystemUsesLightTheme, RegistryValueKind.DWord);
                    pers?.SetValue("EnableTransparency", b.EnableTransparency, RegistryValueKind.DWord);
                }
                using (var desk = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                    desk?.SetValue("AutoColorization", b.AutoColorization, RegistryValueKind.DWord);
                using (var dwm = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\DWM", true))
                    if (b.DwmAccentColor != 0) dwm?.SetValue("AccentColor", b.DwmAccentColor, RegistryValueKind.DWord);
                if (!string.IsNullOrEmpty(b.WallPaper) && File.Exists(b.WallPaper))
                    NativeWin32.SetWallpaper(b.WallPaper);
                NativeWin32.SetDesktopIconsVisible(b.HideIcons == 0);
                NativeWin32.BroadcastThemeChange();
            }
            catch { }
        }

        public static string ExtractDominantHex(string imagePath, bool lightMode)
        {
            if (string.IsNullOrEmpty(imagePath) || !File.Exists(imagePath)) return "#6DA3FF";
            try
            {
                using var orig = new Bitmap(imagePath);
                using var small = new Bitmap(orig, new Size(36, 36));
                double rSum = 0, gSum = 0, bSum = 0, wSum = 0;
                for (int y = 0; y < small.Height; y++)
                {
                    for (int x = 0; x < small.Width; x++)
                    {
                        var c = small.GetPixel(x, y);
                        int max = Math.Max(c.R, Math.Max(c.G, c.B));
                        int min = Math.Min(c.R, Math.Min(c.G, c.B));
                        double sat = max == 0 ? 0 : (double)(max - min) / max;
                        double w = 0.2 + sat * 2.8;
                        rSum += c.R * w; gSum += c.G * w; bSum += c.B * w; wSum += w;
                    }
                }
                int r = (int)Math.Round(rSum / wSum);
                int g = (int)Math.Round(gSum / wSum);
                int b = (int)Math.Round(bSum / wSum);
                double lum = 0.299 * r + 0.587 * g + 0.114 * b;
                if (!lightMode && lum < 125)
                {
                    double boost = 140.0 / Math.Max(40.0, lum);
                    r = Math.Min(245, (int)(r * boost));
                    g = Math.Min(245, (int)(g * boost));
                    b = Math.Min(245, (int)(b * boost));
                }
                return $"#{r:X2}{g:X2}{b:X2}";
            }
            catch { return "#6DA3FF"; }
        }
    }
}
