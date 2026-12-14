<div align="center">

# ✦ Windows 11 Glass Theme Studio (`GlassSuite`)

**A 100% self-built, zero-dependency, offline Glassmorphism desktop environment & theme studio for Windows 11.**

[![.NET 10](https://img.shields.io/badge/.NET-10.0--windows-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/Windows-11-0078D6?style=flat-square&logo=windows11)](https://www.microsoft.com/windows/windows-11)
[![Zero Dependencies](https://img.shields.io/badge/NuGet%20Packages-0-22C55E?style=flat-square)](#security--privacy-architecture)
[![Offline](https://img.shields.io/badge/Network%20Connections-TCP%20%3D%200-10B981?style=flat-square)](#security--privacy-architecture)
[![DLL Injection](https://img.shields.io/badge/DLL%20Injection-None-38BDF8?style=flat-square)](#security--privacy-architecture)
[![License: MIT](https://img.shields.io/badge/License-MIT-F59E0B?style=flat-square)](LICENSE)

*Pure C# WPF + official Win32/DWM APIs — no Windhawk, no Rainmeter, no ExplorerPatcher, no DLL injection, and zero outbound network traffic.*

</div>

---

## Showcase

### Liquid Glass (Dark Mode) — Full Desktop
![Liquid Glass Dark Mode](docs/screenshots/liquid-glass-dark.png)

### Frosted Mist (Light Mode) — Full Desktop
![Frosted Mist Light Mode](docs/screenshots/frosted-mist-light.png)

<details>
<summary><b>More Live Screenshots (Floating Dock, Pure Glass Hidden Icons, Jump-List & Telemetry)</b></summary>

#### Floating Glass Dock with Real Windows Taskbar Sync & Live Battery/Audio Tray
![Floating Glass Dock](docs/screenshots/floating-dock.png)

#### Pure Optical-Glass Hidden Icons (`^`) — Zero Native Taskbar Flash
![Glass Hidden Icons](docs/screenshots/hidden-icons-popup.png)

#### Optical-Glass Right-Click Jump-List (`Minimize`, `New Window`, `Run as Admin`, `Pin/Unpin`, `Close`, `End Task`)
![Glass Dock Jump-List](docs/screenshots/dock-jumplist.png)

#### Live Hardware Telemetry (CPU GHz, RTX GPU °C, RAM) & Offline Windows SMTC Media Session
![Telemetry and Media Widgets](docs/screenshots/telemetry-media.png)

</details>

---

## Why `GlassSuite`?

Most Windows 11 glassmorphism setups rely on stacking 4–5 third-party tools (Windhawk, Rainmeter, Flow Launcher, Nilesoft Shell, DWMBlurGlass) that inject DLLs into `explorer.exe` or `dwm.exe`. That approach introduces anti-cheat conflicts, antivirus false positives, and Explorer crash loops after Windows updates.

`GlassSuite` replaces the entire stack with a **single self-contained C# `.NET 10` executable** (`~16` focused source files, **0 NuGet packages**):

- **Pure C# Optical Glass Engine (`OpticalBackdrop.cs`)**: 3-pass separable Gaussian blur + `1.28×` saturation lift + procedural micro-noise grain + faded specular rim highlight + `DynamicResource` Dark/Light contrast tokens — delivering consistent airy frosted glass even when windows are unfocused (solving Windows Acrylic's flat-grey unfocused fallback).
- **Zero Third-Party Tools & Zero DLL Injection**: Safe with Malwarebytes, Windows Defender, and game anti-cheats.
- **100% Offline (`TCP = 0`)**: Verified zero open sockets or telemetry.
- **1-Click Safe Restore**: Automatically backs up your original Windows wallpaper, accent color, theme mode, and desktop icon visibility on first launch, and restores the native taskbar on exit or crash (`ProcessExit` hook).

---

## Key Features

### 1. Floating Glass Dock, Split Pills & Full Slim Taskbar
- **Real Windows Taskbar Sync (`TaskbarSync.cs`)**: Automatically mirrors your real Windows **Pinned Taskbar apps** (resolved native HD icons with zero shortcut arrow overlays) and **live open desktop windows** with active/running pill indicators.
- **Native Taskbar Behavior (`WS_EX_NOACTIVATE`)**: Clicking an active app icon a 2nd time cleanly minimizes it; clicking again restores it; middle-clicking opens a new instance.
- **Smart Auto-Hide (IntelliHide)**: Smoothly glides down when a maximized window covers the bottom edge and rises when the cursor touches the bottom — staying locked open whenever any popup or right-click menu is active.
- **Hover Live Window Preview**: GPU-accelerated live window thumbnails via official Microsoft `DwmRegisterThumbnail` with a quick close button.
- **Optical-Glass Right-Click Jump-List & Win+X Menu**: Close Window, Force End Task, Minimize/Restore, New Window, Run as Administrator, Open File Location, and real Pin/Unpin to Windows Taskbar. Right-clicking Start opens a glass `Win+X` system menu.
- **Pure Glass Hidden Icons (`^`)**: Scans live background tray apps (`NotifyIconSettings` + active processes) in a pure frosted-glass popup without ever flashing the native Windows taskbar.
- **Glass Quick Settings (3×3) & Glass Calendar**: Real Core Audio COM volume slider (plus **mouse-wheel volume control** & **middle-click mute** directly on the tray!), WMI laptop brightness slider, Wi-Fi, Bluetooth, Screenshot Snip (`Win+Shift+S`), Sound Output, interactive Indonesian Calendar, Notification Center (`Win+N`), and Show Desktop (`Win+D`).
- **Multi-Monitor Aware**: Automatically adapts layout on `DisplaySettingsChanged`.

### 2. Glass Theme Studio (3-Tab Live Customizer)
- **4 Curated Presets**: `Liquid Glass (Obsidian)`, `Frosted Mist (Light)`, `Obsidian Mica (Coding)`, and `Clear Prism (Aurora)`.
- **Real-Time Optical Sliders**: `Blur Intensity (8–44px)`, `Glass Opacity (16–82%)`, `Frosted Micro-Noise Grain (0–10%)`, and `Corner Radius (8–24px)`.
- **5 Built-in 1920×1080 Wallpapers + Custom Upload with Local Auto-Tint**: Extracts dominant accent colors locally and syncs Windows DWM accent, Dark/Light mode, and Windows Terminal Acrylic settings.
- **Smart Modes & Profiles**: Auto Gaming / Low-Battery Mode (`SHQueryUserNotificationState` `QUNS_RUNNING_D3D_FULL_SCREEN`), Auto Day/Night Schedule, Smart Dock Auto-Hide, Glass Volume HUD, Run at Windows Startup (optional `HKCU\...\Run` toggle), Presentation Mode (`Ctrl+Shift+P`), saved profiles, and 1-click Reset.

### 3. Desktop Glass Widgets
- **Hero Typography Clock**: Clean floating light-weight clock with mode subtitle and adaptive light/dark shadow.
- **Hardware Telemetry Widget**: Real-time CPU % + live Turbo Clock (`GHz`), NVIDIA GPU `%` & `°C` (via local `nvidia-smi`), RAM usage, AC/Battery status + remaining time, and double-click to open Task Manager.
- **Live Media Session Widget (SMTC)**: Offline Windows 11 System Media Transport Controls reader showing real playing Song/Video Title, Artist/Channel, Album Art thumbnail, and play/pause-synced animated equalizer.
- **Quick Notes Scratchpad**: Auto-saved local desktop notepad (`QuickNotes.txt`).

### 4. Daily-Driver Glass File Explorer & Glass PowerShell Terminal
- **Glass File Explorer (`GlassExplorerWindow.cs`)**: Real Windows shell file icons, Grid/List view toggle, Sort (`Name`/`Date`/`Size`), Instant Glass Preview Pane (images loaded in memory so files are never locked + code/text preview), inline Rename (`F2`), Cut/Copy/Recursive Folder Paste (`Ctrl+X/C/V`), safe Recycle-Bin delete (`SHFileOperation` `FOF_ALLOWUNDO`), hidden files toggle, multi-drive cards, editable path bar (`Ctrl+L`), live search (`Ctrl+F`), and free corner resize grip.
- **Glass PowerShell Terminal (`GlassTerminalWindow.cs`)**: Real interactive PowerShell execution with `↑/↓` command history and system banner.

### 5. Offline Glass Launcher (`Ctrl + Space`)
- Indexes local Start Menu shortcuts and searches local files in `Desktop`, `Downloads`, and `Documents`.
- Built-in offline math calculator (`1920/16*9`), unit/currency converter (`100usd`, `25c`, `10km`, `5kg`, `16gb`), Clipboard History (`Win+V`), Screenshot Snip, and theme preset switcher.

### 6. Interactive HTML5 Reference Prototype (`index.html`)
- Open [`index.html`](index.html) directly in any browser to test the complete interactive desktop glassmorphism design specification before building.

---

## Keyboard Shortcuts

| Shortcut | Action |
| :--- | :--- |
| `Ctrl + Space` | Toggle Offline Glass Launcher (Apps, Files, Calculator, Conversions) |
| `Ctrl + Shift + P` | Toggle Presentation Mode (hides desktop widgets & desktop icons) |
| `Scroll` on Dock Tray | Adjust Windows Master Volume (`±4%`) + trigger Glass Volume HUD |
| `Middle-Click` on Dock Tray | Toggle System Mute |
| `Middle-Click` on Dock App | Launch a new window / instance |
| `F2` / `F5` / `Del` *(Explorer)* | Inline Rename / Refresh / Safe Delete to Recycle Bin |
| `Ctrl + L` / `Ctrl + F` / `Ctrl + N` *(Explorer)* | Focus Path Bar / Focus Search / Create New Folder |
| `Alt + ←` / `Alt + ↑` *(Explorer)* | Navigate Back / Up one folder |

---

## Requirements & Quick Start

### Prerequisites
- **Windows 11** (64-bit)
- **.NET 10 SDK** (`dotnet --version` >= `10.0`)
- *(Optional)* NVIDIA GPU driver (`nvidia-smi`) for live GPU temperature/utilization telemetry
- *(Optional)* Node.js if you want to regenerate custom wallpapers via `scripts/generate-wallpapers.js`

### Build & Run
```powershell
# 1. Clone the repository
git clone https://github.com/ddiovanda/windows-glass-theme.git
cd windows-glass-theme

# 2. Build Release binary (0 NuGet packages required)
dotnet build GlassSuite/GlassSuite.csproj -c Release -o bin

# 3. Launch GlassSuite
Start-Process .\bin\GlassSuite.exe
```

### Safe Reset & Uninstall
- Click **Reset** inside **Glass Theme Studio** (or right-click the tray icon → **Reset ke Windows Standar**) to immediately restore your original wallpaper, Windows accent/theme, desktop icons, and native taskbar.
- Closing or exiting `GlassSuite.exe` automatically restores the native Windows taskbar via its `ProcessExit` safety hook.

---

## Project Architecture

```text
windows-glass-theme/
├── GlassSuite/
│   ├── GlassSuite.csproj          # net10.0-windows, WPF + WinForms, 0 NuGet packages
│   ├── App.cs                     # Lifecycle, single-instance mutex, hotkeys, tray icon, safety hooks
│   ├── OpticalBackdrop.cs         # 3-pass separable Gaussian blur + micro-noise + specular glass engine
│   ├── GlassStyles.cs             # DynamicResource Dark/Light CSS token system, stadium pills, SVG icons
│   ├── NativeWin32.cs             # Win32/DWM/Core Audio COM/Startup/DwmRegisterThumbnail APIs
│   ├── Models.cs                  # ThemeConfig, presets, local dominant-color extractor, backup/restore
│   ├── SystemGlassService.cs      # Native taskbar sync, Explorer/Notepad DWM backdrop, Auto Gaming & Day/Night
│   ├── TaskbarSync.cs             # Live Windows pinned taskbar + running desktop window synchronizer
│   ├── MediaSessionService.cs     # Offline Windows 11 SMTC live media & thumbnail bridge
│   ├── DockWindow.cs              # Floating Dock, Split Pills, Full Slim, Start Menu & 3×3 Quick Settings
│   ├── GlassTrayAndCalendar.cs    # Pure Glass Hidden Icons, Mini Calendar, DWM Hover Preview, Jump-List Menu
│   ├── WidgetWindows.cs           # Clock, Hardware Telemetry, Live SMTC Media & Quick Notes widgets
│   ├── GlassExplorerWindow.cs     # Daily-driver Glass File Explorer with Preview Pane & file operations
│   ├── GlassTerminalWindow.cs     # Interactive Glass PowerShell Terminal with command history
│   ├── LauncherWindow.cs          # Offline Spotlight-style Glass Launcher
│   ├── StudioWindow.cs            # 3-tab Glass Theme Studio customizer
│   └── TopPillAndOverlays.cs      # Glass Volume/Brightness HUD, Toast, Presentation Exit Pill & Context Menu
├── wallpapers/                    # 5 curated 1920×1080 wallpapers (Midnight Silk, Alabaster Pearl, etc.)
├── scripts/
│   └── generate-wallpapers.js     # Offline procedural 1920×1080 wallpaper generator
├── docs/screenshots/              # Live verification screenshots
├── index.html                     # Standalone interactive HTML5/CSS design reference prototype
└── LICENSE                        # MIT License
```

---

## Security & Privacy Architecture

| Check | Status |
| :--- | :--- |
| Third-Party Executables / Helpers | **0** |
| External NuGet Dependencies | **0** |
| Outbound Network / Telemetry (`TCP`) | **0** |
| DLL Injection / Process Memory Hooking | **None** |
| Strict Compiler Verification | **`0 Warnings, 0 Errors`** (`-p:TreatWarningsAsErrors=true`) |
| Handle & Memory Stability | **Verified flat** (COM/Process/DWM/PerformanceCounter handles disposed cleanly) |

---

## License

Released under the [MIT License](LICENSE).
