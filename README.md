# <img src="docs/icon.png" width="40" alt=""> Chitra

**High-quality wallpapers only, new on your desktop and lock screen every day.**

Chitra is a free desktop app that checks every wallpaper before you see it. It must be sharp on your screen, have the
right shape and come from a good source. It is never stretched, and it is saved without losing detail.

<p align="center">
<a href="https://siddharthkochar.github.io/chitra-bhavan/#download"><img src="docs/download-button.svg" width="270" alt="Download Chitra"></a>
</p>

| ☀️ Light | 🌙 Dark |
|---|---|
| ![Chitra in light colours](docs/light.png) | ![Chitra in dark colours](docs/dark.png) |

## 💎 High quality, every time

Every wallpaper has to pass these checks before you see it:

| Check | Rule |
|---|---|
| 🖥️ **Sharp on your screen** | The original must be at least as large as your screen, so it is never stretched |
| 📐 **Right shape** | Images that would lose more than 30% when cropped are skipped. Those losing 15% or less come first |
| 🌟 **Good sources only** | Wallhalla is chosen by hand. Anyone can upload to Wallhaven, so its images must pass the extra checks below |

Extra checks for Wallhaven:

- 📏 **4K or larger** (3840 × 2160), even if your screen is smaller
- ❤️ **Liked by people:** at least 10 favourites
- 🗜️ **Not heavily compressed:** files that are too small for their size in pixels are skipped, because strong
  compression leaves blocks and blur

When you apply a wallpaper, Chitra starts from the original, not a small preview. The picture is fitted to your exact
screen size and saved as PNG, which loses no detail. Its size is checked once more before it is used.

**Does it work?** We measured fine detail in random Wallhaven images. Without these checks, 14 of 20 had good detail.
With them, 37 of 40 did. No automatic check is perfect, so a weaker image can still appear now and then. If it does,
click **New random**.

## ✨ Features

- 💎 **High quality only:** sharp on your screen, never blurry from stretching
- 🎲 **Random wallpapers:** one click shows a new one
- 📅 **Automatic change:** every day, or any number of hours or days, also when the app is closed
- 🔒 **Wallpaper, lock screen or both**
- 📐 **Fits your screen:** cropped to its exact size
- 🚫 **No repeats:** a used wallpaper returns only after all other matches have been used
- ↩️ **Back and Forward:** return to any of the last 100 wallpapers
- 🔍 **Filters:** type, tag, colour, SFW, Sketchy or NSFW, and lists such as random, top and latest. Each source shows only the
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
