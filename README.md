# sercomd

Tray app that shows a notification when a COM port appears or disappears, and lists the current ports when you press a hotkey.

| Port plugged in | Hotkey: current ports |
| --- | --- |
| ![Windows toast: Connected, COM7 - Silicon Labs CP210x USB to UART Bridge](docs/toast.png) | <picture><source media="(prefers-color-scheme: dark)" srcset="docs/ports-dark.png"><img alt="sercomd popup listing four COM ports" src="docs/ports.png"></picture> |

## Install

Run `sercomd-setup-<version>.exe` from [Releases](https://github.com/tactical-snacks/sercomd/releases). It installs for the current user only (no admin) into `%LOCALAPPDATA%\Programs\sercomd`. An option (on by default) starts sercomd at login. The setup exe isn't code-signed, so SmartScreen will warn: click **More info**, then **Run anyway**.

## Build

`build.cmd` builds `sercomd.exe` with the C# compiler that ships with Windows (.NET Framework 4.8). No SDK needed. `icon.ps1` draws `sercomd.ico`; rerun it only to change the icon.

To build the installer, run `ISCC sercomd.iss` ([Inno Setup 6](https://jrsoftware.org/isinfo.php)). It writes `dist\sercomd-setup-<version>.exe`. The version comes from `AssemblyInformationalVersion` in `sercomd.cs`.

## Use

- Run `sercomd.exe`. **Start at login** in the tray menu turns starting at login on or off (it's stored in the HKCU Run key).

  ![sercomd tray menu](docs/menu.png)

- Hotkey (default `Ctrl+Shift+C`) or left-click the tray icon: list the current ports. To turn the hotkey off, leave it empty (`hotkey=`).
- Config is `sercomd.ini`, next to the exe. It's created on first run. After editing, use **Reload config** in the tray menu.

```ini
hotkey=Ctrl+Shift+C
include=
exclude=*Bluetooth*, COM1
```

If `include` is set, only ports that match it are reported. A pattern can match the port name (`COM3`), the friendly name, or the label `COM3 - USB Serial Device`. Patterns use `*` and `?` and ignore case.

`log=1` writes device events and scan results to `sercomd.log`.

## Notes

- Ports come from SetupAPI: the Ports class plus the COM port interface. Anything else in `HARDWARE\DEVICEMAP\SERIALCOMM` is added by name only. Bluetooth and virtual ports are listed too; use `exclude` to hide them.
- A message of up to 2 lines is a Windows toast (Do Not Disturb hides it). Anything longer goes in sercomd's own popup in the bottom-right corner, because toasts cut text off at 4 lines. The popup doesn't take focus, closes when clicked, and closes after 6 s unless the mouse is over it.
- The hotkey is global, so the app that holds it takes it from every other app. `Ctrl+Shift+C` is also copy in Windows Terminal and DevTools in browsers.

## AI disclosure

This project was written with the help of AI (Claude Code).
