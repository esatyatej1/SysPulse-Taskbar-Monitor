# Security

## Report a vulnerability

Please don't open a public issue. Use [private vulnerability reporting](https://github.com/esatyatej1/SysPulse-Taskbar-Monitor/security/advisories/new) instead, and include the version, the steps to reproduce it and what an attacker could do.

Fixes go into the latest release only.

## What SysPulse can and can't do

- Runs with your normal user rights. It never asks for admin rights and installs no driver or service.
- Makes no network connections itself. The live wallpaper runs Claude's own program, if installed, to read plan limits, and that program goes online.
- Writes only to `%LOCALAPPDATA%\Programs\SysPulse`, one Start menu shortcut, and its own entries under `HKEY_CURRENT_USER`.

Releases are built by GitHub Actions from this repository. See [Check your download](README.md#check-your-download) to verify one.
