# 🏛️ Chitra Bhavan

## चित्र भवन, the house of pictures

<p align="center"><img src="docs/chitra-bhavan.svg" alt="A gallery wall with three framed pictures under a row of arches" width="760"></p>

<p align="center">
<img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white" alt=".NET 10">
<img src="https://img.shields.io/badge/UI-Avalonia-8B44AC" alt="Avalonia">
<img src="https://img.shields.io/badge/Linux-KDE%20Plasma%206-1D99F3?logo=kde&logoColor=white" alt="KDE Plasma 6 on Linux">
</p>

## 📜 The story

Imagine an old gallery with thousands of pictures. There are mountains in one hall and galaxies in the next. Down the
corridor are neon cities, sleeping cats and a sunset nobody remembers painting.

Nobody can see them all in one visit. So the gallery comes to you.

Every day, just after midnight, one picture is taken from its hall, cut to the exact size of your wall and hung there
before you wake up. Once a picture has had its day, it waits until all the others have had theirs.

You can also walk through the halls yourself. Did you hurry past something beautiful? Turn around. It is still there.

> **Chitra** (चित्र) means *picture*. **Bhavan** (भवन) means *a grand house*.
> **Chitrā** (चित्रा) is also a bright star, looked after by Tvashta, the craftsman god who gives all things their form.

The gallery is **Chitra Bhavan**. The app that opens its doors is **Chitra**.

## 🖼️ What you can do inside

| | |
|---|---|
| 🎲 **New random** | See another picture |
| ⬅️ ➡️ **Back and Forward** | Return to any of the last 100, even after a restart |
| 🖥️ 🔒 **Apply** | Hang it as wallpaper, lock screen or both |
| 🌅 **Automatic change** | Every day by default, or any number of hours or days. Works with the app closed |
| 🚫 **No repeats** | An applied picture returns only after every other match has been used |
| 📐 **Fitted to your screen** | Cropped to its exact size, never enlarged |

## 🧭 Finding your hall

- 📋 **Lists:** random, hot, top, best or latest
- 🎨 **Types:** abstract, anime, dark, nature, space and more
- 🏷️ **Tags:** type any tag, or click one under the picture on screen
- 🌈 **Colour** and 🔞 **SFW or NSFW**, where the source supports them

Settings that a source does not support are hidden.

## 🗺️ Where the pictures come from

| Source | Collection | Good to know |
|---|---|---|
| [Wallhalla](https://wallhalla.com) | Small, chosen by hand | Its terms forbid bulk downloading, so Chitra downloads in full only what you apply |
| [Wallhaven](https://wallhaven.cc) | Very large, uploaded by anyone | Only 4K or larger, with 10 or more favourites and light compression. Images marked NSFW need your own API key |

Chitra is not connected to either site. The pictures belong to their creators, and none are stored in this repository.

## 🚀 Open the doors

You need Linux with KDE Plasma 6, and the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build it.

```sh
git clone https://github.com/siddharthkochar/chitra-bhavan.git
cd chitra-bhavan
dotnet run -c Release
```

📦 To make a single file that runs without .NET:

```sh
dotnet publish -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
./publish/Chitra
```

⏰ The daily change is on by default. The first start sets up a timer for your user. To stop it, untick
**Change automatically every** in the app.

## 🔧 Behind the walls

- ⏱️ **Timer:** `chitra.timer`, a systemd user timer, starts `Chitra --auto-change` every hour, and it changes the picture
  only when due. If you move the program file, open it once. Log: `journalctl --user -u chitra`
- 📏 **Fit:** pictures that would lose more than 30% when cropped are skipped; those losing 15% or less are preferred
- 🖥️ **Several screens:** all get the same picture, sized for the largest
- ⚙️ **Settings:** `~/.config/chitra/settings.json`. This file holds your API key, so do not share it
- 🕰️ **History and pictures:** `~/.local/share/chitra` (the newest 20 pictures are kept)

## 🧱 Add a new wing

| To add | Implement | Then return it from |
|---|---|---|
| 🗺️ A source | `Sources/IWallpaperSource.cs` | `WallpaperSources.All` |
| 🖥️ A desktop or operating system | `Desktops/IDesktop.cs` | `Desktop.Detect` |
| ⏰ A scheduler | `Scheduling/IScheduler.cs` | `Scheduler.Current` |

Windows and macOS are not supported yet.
