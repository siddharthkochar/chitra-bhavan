# 🖼️ Chitra

**A free desktop app that finds beautiful wallpapers and changes your wallpaper and lock screen automatically, every day.**

<p align="center">
<a href="https://siddharthkochar.github.io/chitra-bhavan/"><img src="https://img.shields.io/badge/⬇️_Download_Chitra-0a7bc2?style=for-the-badge" alt="Download Chitra" height="42"></a>
</p>

| ☀️ Light | 🌙 Dark |
|---|---|
| ![Chitra in light colours](docs/light.png) | ![Chitra in dark colours](docs/dark.png) |

## ✨ Features

- 🎲 **Random wallpapers:** one click shows a new one
- 📅 **Automatic change:** every day, or any number of hours or days, also when the app is closed
- 🔒 **Wallpaper, lock screen or both**
- 📐 **Fits your screen:** cropped to its exact size and never enlarged
- 🚫 **No repeats:** a used wallpaper returns only after all other matches have been used
- ↩️ **Back and Forward:** return to any of the last 100 wallpapers
- 🔍 **Filters:** type, tag, colour, SFW or NSFW, and lists such as random, top and latest. Each source shows only the
  filters it supports

## 💻 Supported systems

| System | Status | Wallpaper | Lock screen |
|---|---|---|---|
| 🐧 Linux with KDE Plasma 6 | ✅ Ready | ✅ | ✅ |
| 🪟 Windows 10 and 11 | 🧪 Beta | ✅ | ✅ |
| 🍎 macOS | 🧪 Beta, not tested on a Mac yet | ✅ | ❌ Not possible on macOS |

## ⬇️ Install

There is nothing to install. [Download Chitra](https://siddharthkochar.github.io/chitra-bhavan/), put it in a folder
where it can stay, and open it.

- 🐧 **Linux:** extract the file first, then open `Chitra`.
- 🪟 **Windows:** if Windows shows a blue warning, choose **More info**, then **Run anyway**. The app is not signed.
- 🍎 **macOS:** move Chitra to **Applications** first. If macOS blocks it, open **System Settings**,
  **Privacy & Security**, and choose **Open Anyway**.

The daily change is on from the first start. To stop it, untick **Change automatically every**. If you move the app
later, open it once so that the daily change can find it again.

## 🌐 Wallpaper sources

| Source | Wallpapers | Good to know |
|---|---|---|
| [Wallhalla](https://wallhalla.com) | Small collection, chosen by hand | |
| [Wallhaven](https://wallhaven.cc) | Very large collection | Only popular images of 4K or larger are used. Images marked NSFW need your own free API key |

Chitra is not connected to these sites. The wallpapers belong to their creators.

## 🛠️ For developers

Built with C#, .NET 10 and [Avalonia](https://avaloniaui.net).

```sh
git clone https://github.com/siddharthkochar/chitra-bhavan.git
cd chitra-bhavan
dotnet run -c Release
```

| To add | Implement | Then return it from |
|---|---|---|
| 🌐 A source | `Sources/IWallpaperSource.cs` | `WallpaperSources.All` |
| 🖥️ A desktop | `Desktops/IDesktop.cs` | `Desktop.Detect` |
| ⏰ A scheduler | `Scheduling/IScheduler.cs` | `Scheduler.Current` |

- 📦 `tools/package.sh` builds the downloads for all systems.
- ⚙️ On Linux, settings are in `~/.config/chitra` and pictures in `~/.local/share/chitra`. The settings file holds your
  API key, so do not share it.
