<h1 align="center">SysPulse</h1>

<p align="center"><b>Your Windows 11 PC, alive on your desktop.</b><br>
A live CPU, GPU, RAM and network monitor for your taskbar, and a 3D wallpaper where every glowing block is one of your processor cores.</p>

<p align="center">
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/releases/latest/download/SysPulseSetup.exe"><img src="https://img.shields.io/badge/Download_for_Windows_11-4CB4FF?style=for-the-badge&logoColor=white" alt="Download SysPulse for Windows 11"></a>
</p>

<p align="center">
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/releases/latest"><img src="https://img.shields.io/github/v/release/esatyatej1/SysPulse-Taskbar-Monitor?label=release&color=4FDDA0" alt="Latest release"></a>
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/actions/workflows/build.yml"><img src="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/actions/workflows/build.yml/badge.svg" alt="Build status"></a>
  <a href="#licence"><img src="https://img.shields.io/badge/license-MIT%20%2B%20Wallpaper-B794FF" alt="MIT and SysPulse Wallpaper licences"></a>
  <a href="https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/stargazers"><img src="https://img.shields.io/github/stars/esatyatej1/SysPulse-Taskbar-Monitor?color=FFC15E" alt="GitHub stars"></a>
</p>

<p align="center"><a href="https://esatyatej1.github.io/SysPulse-Taskbar-Monitor/">Website</a> · <b>English</b> · <a href="README.zh-CN.md">简体中文</a> · <a href="README.es.md">Español</a> · <a href="README.hi.md">हिन्दी</a></p>

<p align="center">
  <img src="docs/silicon-live.webp" alt="Silicon, the SysPulse 3D live wallpaper: processor cores as glowing blocks that rise with load, changing from blue to purple, green and red" width="100%">
</p>
<p align="center"><sub>The Silicon wallpaper, drawn live by your graphics card. Shown with sample values.</sub></p>

<p align="center">
  <img src="docs/demo.webp" alt="SysPulse in the Windows 11 taskbar: live network speed, CPU, GPU with temperature and memory, and RAM" width="100%">
</p>

## Why SysPulse

- **See everything at a glance.** CPU, GPU, RAM, network speed, GPU temperature and video memory, without opening Task Manager
- **A desktop worth looking at.** Two live wallpapers, a matching screen saver and four colour themes
- **Tiny.** One small file, well under 1 MB, with nothing else to install
- **Safe to try.** No admin rights, no driver and no background service. It uninstalls like any other app
- **Private.** No telemetry, no ads, no account. SysPulse itself makes no internet connections

## Install

1. **[Download SysPulseSetup.exe](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/releases/latest/download/SysPulseSetup.exe)**
2. Open it and click **Install**

That's it. SysPulse appears in your taskbar next to the tray icons.

<!-- until-1.4 -->
> [!IMPORTANT]
> The live wallpapers, screen saver, themes and keyboard lights are part of **version 1.4, which is not released yet**. The download above is 1.3, with the taskbar monitor and floating card. To get the wallpapers today, [build it yourself](#build-it-yourself): it takes one command.
<!-- /until-1.4 -->

> [!NOTE]
> SysPulse is not code-signed yet, so Windows may show "Windows protected your PC" the first time. If you are happy to go on, choose **More info**, then **Run anyway**. You can [check your download](#check-your-download) first.

**Update:** run the newer setup file. Your settings are kept.
**Remove:** Settings > Apps > Installed apps > SysPulse > Uninstall.

## In your taskbar

<img src="docs/taskbar.png" alt="SysPulse strip on a dark and a light taskbar, showing network speed, CPU, GPU with temperature and memory, and RAM" width="640">

- Animated rings for **CPU, GPU and RAM** that turn red at 90%
- **Network** download and upload speed
- **GPU temperature and video memory**, with no admin rights or plugin. The temperature turns red at 85 °C
- Follows a dark or light taskbar, makes room when your apps need it, and hides during fullscreen games and video

**Prefer graphs?** Untick **Show in taskbar** for a frosted glass card with one-minute graphs that stays on top of your windows.

<img src="docs/card.webp" alt="SysPulse floating card with one-minute graphs for CPU, GPU, RAM and network" width="640">

## On your desktop

Right-click SysPulse and choose a wallpaper. It takes the place of the taskbar widget and sits behind your desktop icons. Your own wallpaper is never changed: go back to the widget and it is there again.

### Silicon: your processor as a glowing 3D city

- Every block is one core. It rises and brightens with load, and glows hot near 90%
- Light runs along the circuit lines, faster as the graphics card and network get busier
- The glowing edge of the chip shows how full the memory is

### Ribbons: calm light, more readings

<img src="docs/wallpaper.webp" alt="Ribbons live wallpaper: clock, dials, and cards for processor cores, busiest apps, drives and system" width="100%">

- Three ribbons of light follow the CPU, the graphics card and the network
- Cards for every processor core, the busiest apps, drives, video memory, battery and uptime

### Four colours, one click

<img src="docs/themes.webp" alt="The Silicon wallpaper in blue, purple, green and red" width="100%">

Right-click the SysPulse icon next to the clock. **Colour** switches between Blue, Purple, Green and Red. **Show** turns the busiest apps, the drives and the Claude limits on or off.

### More that comes with it

- **Matching keyboard lights.** Your keyboard and case lights can follow the wallpaper, on devices that support Dynamic Lighting. Tested on ASUS ROG Strix G16 laptops
- **Matching screen saver.** The same picture fills the screen while you are away, and any key brings up the normal Windows sign-in
- **Claude plan limits.** If you use Claude Code or the Claude desktop app, the wallpaper shows how much of your plan is used and when it resets

<details>
<summary><b>How it saves power</b></summary>

- The wallpaper rests while a window covers the desktop, while the PC is locked and while the display is off
- On battery the picture stays still and the numbers keep updating
- Silicon uses more of the graphics card than Ribbons: about 15% of an RTX 5060 laptop GPU at 2560x1600, with other programs going first

</details>

<details>
<summary><b>About the screen saver and locking</b></summary>

- It is off until you turn it on: right-click > **Screen saver** and choose when it starts
- Windows does the locking and the sign-in, not SysPulse
- To lock straight away, choose **Lock now**, or **Lock with SysPulse** in the Start menu. During the first few seconds Windows lets you back in without signing in
- Anyone who can see your screen can see the readings
- Win+L still shows the standard Windows lock screen

</details>

<details>
<summary><b>About the Claude limits</b></summary>

SysPulse asks Claude's own program every five minutes, which uses no tokens. Claude makes that connection, and SysPulse never sees your sign-in. Turn it off with **Show** > **Claude limits**.

</details>

## Simple to control

<table>
<tr>
<td width="50%"><img src="docs/menu.png" alt="SysPulse right-click menu"></td>
<td width="50%"><img src="docs/setup.png" alt="SysPulse setup window"></td>
</tr>
</table>

| To do this | Do this |
|---|---|
| Move it along the taskbar | Drag it left or right |
| Show or hide network and GPU details in the taskbar | Right-click > **Show** |
| Switch between two GPUs | Right-click > **GPU to show** |
| Put it back in place | Right-click > **Reset position** |
| Change the colours | Right-click the icon next to the clock > **Colour** |
| Choose what the wallpaper shows | Right-click the icon next to the clock > **Show** |
| Use the screen saver | Right-click > **Screen saver** |
| Switch between the widget and the live wallpapers | Right-click > **Widget**, **Ribbons wallpaper** or **Silicon 3D wallpaper** |
| Stop it starting with Windows | Right-click > **Start with Windows** |
| Switch the floating card's size | Double-click it |

<sub>Images are drawn by the app itself, with sample values.</sub>

## Is SysPulse right for you?

SysPulse is for people who want their readings straight after a two-click install. Other good tools suit other needs:

| If you want | Look at |
|---|---|
| Usage, network and GPU temperature with no setup, and a live wallpaper to match | **SysPulse** |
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

**Will the wallpaper slow down my games?**
No picture is drawn while a window covers the desktop, so it rests while a fullscreen game is open.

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

On the development PC, the taskbar monitor used about 4% of one CPU core (under 0.2% of the whole 24-thread processor) and about 80 MB of memory.

## Requirements and limits

- **Windows 11, 64-bit.** Everything it needs is already part of Windows.
- Developed and tested with NVIDIA and Intel graphics. AMD uses the same Windows interfaces but has not been tested. [Tell us how it goes](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/issues).
- Windows 11 has no official way to add items to the taskbar, so SysPulse places itself exactly over the empty space. If the taskbar is completely full, it can overlap app icons.
- It shows on the main display's taskbar only.
- An auto-hiding taskbar has not been tested yet.
- CPU temperature is left out on purpose. Reading it reliably needs a kernel driver with admin rights.

## Privacy and security

SysPulse only reads usage figures from Windows. It makes no network connections itself and collects nothing. The one exception to reading from Windows is the live wallpaper, which asks Claude's own program for your plan limits if you have it. The source is eight C# files, so you can read all of it.

It writes to these places, for your user account only, and uninstalling removes them:

- `%LOCALAPPDATA%\Programs\SysPulse`: the app and its settings
- A Start menu shortcut
- Registry entries for starting with Windows and for the Installed apps list
- If you turn on the screen saver: your Windows screen saver settings, and a second Start menu shortcut. Turning it off puts your earlier settings back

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
| `src/Ui.cs` | The widget, graphs, menu and setup window |
| `src/Saver.cs` | The screen saver |
| `src/Wallpaper.cs` | The live wallpaper and its extra readings |
| `src/Silicon.cs` | The 3D wallpaper |
| `src/Lights.cs` | Keyboard and case lights that follow the wallpaper |
| `src/Tint.cs` | The colour themes and which readings are shown |
| `src/Look.cs` | The choice between widget and wallpapers, and the icon next to the clock |

## Like it?

If SysPulse earned a place on your PC, a ⭐ **[star](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor)** helps other people find it.

## Join in

- **Found a bug or have an idea?** [Open an issue](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/issues/new/choose).
- **Have a question or a setup to show?** Use [Discussions](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/discussions).
- **Want to help?** Testing on AMD graphics is the most useful thing right now. See [CONTRIBUTING.md](CONTRIBUTING.md).

Planned: a hover panel with the busiest apps, alerts for heat and low memory, and now playing controls.

## Licence

The taskbar monitor is under the [MIT licence](LICENSE). The live wallpapers, screen saver, themes and lights are under the [SysPulse Wallpaper Licence](LICENSE-WALLPAPER.md): free to use, change and share, as long as the "Designed by © Satya Tej Enumula" credit stays on screen.

Made by [Satya Tej Enumula](https://github.com/esatyatej1).
