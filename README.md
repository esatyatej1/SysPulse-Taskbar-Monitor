<p align="center">
  <img src="docs/hero.png" alt="SysPulse: live CPU, GPU, RAM and network usage in the Windows 11 taskbar" width="100%">
</p>

<p align="center">
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/releases/latest/download/SysPulseSetup.exe"><img src="https://img.shields.io/badge/Download_for_Windows_11-4CB4FF?style=for-the-badge&logoColor=white" alt="Download SysPulse for Windows 11"></a>
</p>

<p align="center">
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/releases/latest"><img src="https://img.shields.io/github/v/release/esatyatej1/SysPulse-Taskbar-Monitor?label=release&color=4FDDA0" alt="Latest release"></a>
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/actions/workflows/build.yml"><img src="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/actions/workflows/build.yml/badge.svg" alt="Build status"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-B794FF" alt="MIT licence"></a>
</p>

**SysPulse is a free, lightweight system monitor that lives in the Windows 11 taskbar.** See your CPU, GPU, RAM, network speed, GPU temperature and video memory at a glance, without opening Task Manager or covering your windows.

- **Under 100 KB** to download, with nothing else to install
- **No admin rights, no driver, no background service**
- **No telemetry, no ads, no account.** It never connects to the internet

## Install

1. **[Download SysPulseSetup.exe](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/releases/latest/download/SysPulseSetup.exe)**
2. Open it and click **Install**

That's it. SysPulse appears in your taskbar next to the tray icons.

> [!NOTE]
> SysPulse is not code-signed yet, so Windows may show "Windows protected your PC" the first time. If you are happy to go on, choose **More info**, then **Run anyway**. You can [check your download](#check-your-download) first, or [build it yourself](#build-it-yourself) in one step.

**Update:** run the newer setup file. Your settings are kept.
**Remove:** Settings > Apps > Installed apps > SysPulse > Uninstall.

## What you get

### In the taskbar

<img src="docs/taskbar.png" alt="SysPulse strip on a dark and a light taskbar, showing network speed, CPU, GPU with temperature and memory, and RAM" width="560">

- Animated rings for **CPU, GPU and RAM**. They turn red at 90%
- **Network** download and upload speed
- **GPU temperature and video memory**. The temperature turns red at 85 °C
- Colours follow a dark or light taskbar
- Gives way to your apps: the extra parts hide when the taskbar gets full, and return when there is room
- Hides while a game or video is fullscreen

### Or as a floating card

<img src="docs/card.png" alt="SysPulse floating card with one-minute graphs for CPU, GPU, RAM and network" width="560">

A frosted glass card with one-minute graphs that stays on top of your other windows. Right-click SysPulse and untick **Show in taskbar** to use it.

### Simple to control

<table>
<tr>
<td width="50%"><img src="docs/menu.png" alt="SysPulse right-click menu"></td>
<td width="50%"><img src="docs/setup.png" alt="SysPulse setup window"></td>
</tr>
</table>

| To do this | Do this |
|---|---|
| Move it along the taskbar | Drag it left or right |
| Show or hide network and GPU details | Right-click > **Show** |
| Switch between two GPUs | Right-click > **GPU to show** |
| Put it back in place | Right-click > **Reset position** |
| Stop it starting with Windows | Right-click > **Start with Windows** |
| Switch the floating card's size | Double-click it |

<sub>Images are drawn by the app itself, with sample values.</sub>

## How the numbers are measured

| Reading | Source |
|---|---|
| CPU | Windows system times, across all cores |
| GPU | Windows GPU performance counters. Shows the busiest engine, like Task Manager |
| GPU temperature | The graphics driver, through Windows |
| Video memory | Windows GPU memory counters. For graphics built into the processor, this is shared memory |
| RAM | Windows memory status |
| Network | All connected physical adapters added up. VPN traffic is not counted twice |

On the development PC, SysPulse used about 4% of one CPU core (under 0.2% of the whole 24-thread processor) and about 80 MB of memory.

## Requirements and limits

- **Windows 11, 64-bit.** Everything it needs is already part of Windows.
- Developed and tested with NVIDIA and Intel graphics. AMD uses the same Windows interfaces but has not been tested. [Tell us how it goes](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/issues).
- Windows 11 has no official way to add items to the taskbar, so SysPulse places itself exactly over the empty space. If the taskbar is completely full, it can overlap app icons.
- It shows on the main display's taskbar only.
- An auto-hiding taskbar has not been tested yet.
- CPU temperature is left out on purpose. Reading it reliably needs a kernel driver with admin rights.

## Privacy and security

SysPulse only reads usage figures from Windows. It makes no network connections and collects nothing. The source is two C# files, so you can read all of it.

It writes to these places, for your user account only, and uninstalling removes them:

- `%LOCALAPPDATA%\Programs\SysPulse`: the app and its settings
- A Start menu shortcut
- Registry entries for starting with Windows and for the Installed apps list

### Check your download

Releases are built from this source by GitHub Actions, not on a personal PC. With the [GitHub CLI](https://cli.github.com) you can confirm that your file came from here:

```powershell
gh attestation verify SysPulseSetup.exe --repo esatyatej1/SysPulse-Taskbar-Monitor
```

Each release also includes a SHA-256 checksum:

```powershell
Get-FileHash SysPulseSetup.exe
```

## Build it yourself

No SDK or Visual Studio needed. The build uses the C# compiler that comes with Windows:

```powershell
git clone https://github.com/esatyatej1/SysPulse-Taskbar-Monitor
cd SysPulse-Taskbar-Monitor
powershell -ExecutionPolicy Bypass -File build.ps1
```

This creates `SysPulseSetup.exe` in the same folder.

| File | What it holds |
|---|---|
| `src/SysPulse.cs` | Readings, taskbar placement, settings, install and uninstall |
| `src/Ui.cs` | Everything drawn on screen: rings, graphs, menu and setup window |

## Ideas for later

- Hover panel with the apps using the most CPU, GPU and RAM
- Alerts for high temperature, low memory and low disk space
- Now playing controls

Found a bug or have an idea? [Open an issue](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/issues). If SysPulse is useful to you, a ⭐ helps other people find it.

## Licence

[MIT](LICENSE). Made by [Satya Tej Enumula](https://github.com/esatyatej1).
