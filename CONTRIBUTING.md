# Contributing to SysPulse

Bug reports, ideas, test results and code are all welcome.

## The quickest ways to help

- **Try it on hardware we don't have.** AMD graphics, small taskbars, several displays and auto-hiding taskbars all need testing. Say what you saw in an [issue](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/issues), even if it simply worked.
- **Correct a translation** of the README.
- **Pick an issue** marked [good first issue](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/labels/good%20first%20issue).

## Change the code

You need Windows 11 and nothing else.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

- `src/SysPulse.cs` holds the readings, taskbar placement, settings and setup.
- `src/Ui.cs` holds the widget, menu and setup window.
- `src/Saver.cs` holds the screen saver.
- `src/Wallpaper.cs` holds the live wallpaper and its extra readings.
- `src/Silicon.cs` holds the 3D wallpaper, with its Direct3D code and shaders.
- `src/Lights.cs` holds the keyboard and case lights, and `src/Tint.cs` the colour themes.
- `src/Look.cs` holds the choice between the widget and the wallpapers, and the icon next to the clock.
- The compiler that ships with Windows supports **C# 5**, so newer syntax such as `$"..."` and `?.` won't build.

Changes to the wallpaper files come under [LICENSE-WALLPAPER.md](LICENSE-WALLPAPER.md), and everything else under [MIT](LICENSE).

## What fits SysPulse

SysPulse stays small and trustworthy. Please keep to these:

- No admin rights, kernel drivers or background services
- No telemetry or network connections
- No extra downloads or packages
- Low CPU use, since it runs all day

For anything large, open an issue first so we can agree on the approach. In the pull request, say what you changed and how you tested it. A screenshot helps for visual changes.
