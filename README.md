<p align="center">
  <img src="docs/demo.webp" alt="SysPulse: live CPU, GPU, RAM and network usage in the Windows 11 taskbar" width="100%">
</p>

<p align="center">
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/releases/latest/download/SysPulseSetup.exe"><img src="https://img.shields.io/badge/Download_for_Windows_11-4CB4FF?style=for-the-badge&logoColor=white" alt="Download SysPulse for Windows 11"></a>
</p>

<p align="center">
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/releases/latest"><img src="https://img.shields.io/github/v/release/esatyatej1/SysPulse-Taskbar-Monitor?label=release&color=4FDDA0" alt="Latest release"></a>
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/actions/workflows/build.yml"><img src="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/actions/workflows/build.yml/badge.svg" alt="Build status"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-B794FF" alt="MIT licence"></a>
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/stargazers"><img src="https://img.shields.io/github/stars/esatyatej1/SysPulse-Taskbar-Monitor?color=FFC15E" alt="GitHub stars"></a>
</p>

<p align="center"><a href="https://esatyatej1.github.io/SysPulse-Taskbar-Monitor/">Website</a> · <b>English</b> · <a href="README.zh-CN.md">简体中文</a> · <a href="README.es.md">Español</a> · <a href="README.hi.md">हिन्दी</a></p>

# SysPulse: taskbar system monitor for Windows 11

**SysPulse is a free, lightweight system monitor that lives in the Windows 11 taskbar.** See your CPU, GPU, RAM, network speed, GPU temperature and video memory at a glance, without opening Task Manager or covering your windows.

- **GPU temperature without admin rights** or a plugin
- **84 KB** to download, with nothing else to install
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

<img src="docs/card.webp" alt="SysPulse floating card with one-minute graphs for CPU, GPU, RAM and network" width="560">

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

## Is SysPulse right for you?

SysPulse does one job: the readings most people want, in the taskbar, straight after a two-click install. Other good tools suit other needs:

| If you want | Look at |
|---|---|
| Usage, network and GPU temperature with no setup | **SysPulse** |
| Skins, plugins and many more taskbar items | [TrafficMonitor](https://github.com/zhongyang219/TrafficMonitor) |
| Every sensor, such as CPU temperature, fans and voltages | [Libre Hardware Monitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) |
| To design your own desktop widgets | [Rainmeter](https://github.com/rainmeter/rainmeter) |

## Common questions

**How do I show CPU usage in the Windows 11 taskbar?**
Windows 11 has no built-in setting for it. Install SysPulse, and CPU, GPU and RAM usage appear beside your tray icons.

**Can I see GPU temperature in the taskbar?**
Yes, together with video memory. If your graphics driver doesn't report a temperature, you see the memory only.

**Can I see internet speed in the taskbar?**
Yes, download and upload. To see only some readings, right-click > **Show**.

**Does it work with games?**
It hides while a game is fullscreen and comes back afterwards. It is not an in-game overlay.

**Will it slow down my PC?**
See the measured figures below. If yours are much higher, please [report it](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/issues).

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

## Join in

- **Works for you?** A ⭐ helps other people find SysPulse.
- **Found a bug or have an idea?** [Open an issue](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/issues/new/choose).
- **Have a question or a setup to show?** Use [Discussions](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/discussions).
- **Want to help?** Testing on AMD graphics is the most useful thing right now. See [CONTRIBUTING.md](CONTRIBUTING.md).

Planned: a hover panel with the busiest apps, alerts for heat and low memory, and now playing controls.

## Licence

[MIT](LICENSE). Made by [Satya Tej Enumula](https://github.com/esatyatej1).
