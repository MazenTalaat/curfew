<p align="center">
  <img src="Assets/curfew.png" width="96" alt="Curfew icon">
</p>

<h1 align="center">Curfew</h1>

<p align="center">
  A shutdown timer for Windows that doesn't look like a 2004 utility.<br>
  Shut down, restart, sleep, lock or just get reminded — after a countdown or at a set time.
</p>

<p align="center">
  <a href="../../releases/latest"><b>⬇ Download the installer</b></a>
</p>

<p align="center">
  <img src="docs/tour.gif" width="452" alt="Picking an action, setting a time, switching to dark mode and running the timer">
</p>

## Install

1. Grab **`Curfew-Setup.exe`** from the [latest release](../../releases/latest).
2. Run it and press **Install**. It installs for your account only, so there's no admin prompt.
3. Find Curfew in the Start menu (and on the desktop, if you kept that option).

To remove it, use **Settings › Apps › Curfew**. Running a newer setup updates it in place.

> **Requires** the [.NET Desktop Runtime 9](https://dotnet.microsoft.com/download/dotnet/9.0) or newer
> (Windows will offer to install it on first launch if it's missing).
> The installer isn't code-signed, so SmartScreen may say *"Windows protected your PC"*.
> Click **More info › Run anyway**.

## What it can do

| Action | What happens |
|---|---|
| **Shut down** | `shutdown /s` (add *Force apps to close* to skip "unsaved work" prompts) |
| **Restart** | `shutdown /r` |
| **Sleep** | Suspends to RAM |
| **Hibernate** | Suspends to disk (greyed out if hibernation is off on the PC) |
| **Sign out** | Ends your Windows session |
| **Lock** | Locks the workstation |
| **Screen off** | Turns the display off (move the mouse to wake it) |
| **Just remind** | Shows a "Time's up" card, nothing else |

- **Countdown** (*in 1 h 30 min*) or **At a time** (*at 23:30*, rolling over to tomorrow if it's already past).
- **A heads-up a minute before**, with *+10 min* and *Cancel*, so you never lose work to your own timer.

  <img src="docs/heads-up.gif" width="340" alt="Heads-up popup counting down">

- **Tray icon** whose ring drains as time runs out. Right-click it to pause, add 10 minutes, cancel, or quick-start
  a 30 min / 1 h / 2 h timer. Closing the window while a timer runs keeps it going in the tray.
- **Won't be eaten by sleep.** While a timer is pending, the PC isn't allowed to idle-sleep.
- **Light, dark, or follow Windows.** Toggle it from the title bar.
- The taskbar button shows progress and the window title shows the time left.
- Tiny: a ~370 KB single exe.

## Screenshots

| Dark | Light | Running |
|---|---|---|
| ![Dark](screenshots/dark.png) | ![Light](screenshots/light.png) | ![Running](screenshots/running.png) |

| Tray menu | Installer |
|---|---|
| ![Tray menu](screenshots/tray-menu.png) | ![Installer](screenshots/setup.png) |

## Keyboard

| Key | Does |
|---|---|
| Scroll or <kbd>↑</kbd> <kbd>↓</kbd> on a number | Adjust it (hold <kbd>Shift</kbd> for steps of 5) |
| <kbd>Enter</kbd> | Start |
| <kbd>Space</kbd> | Pause / resume |
| <kbd>Esc</kbd> | Cancel |

## Build from source

Needs the .NET 9 SDK.

```powershell
.\build.ps1        # → dist\Curfew-Setup.exe
```

The same exe is both the installer and the app: named `*Setup*` (or run with `--install`) it shows the
installer, otherwise it runs the timer. `--tray` starts it hidden in the tray, and `--uninstall` removes it.

- `tools/make_icon.py` regenerates the icon (needs Pillow).
- `tools/record_gif.py` records a window of a running process into a GIF, which is how the demos above were made.

Settings live in `%APPDATA%\Curfew\settings.json`.

## License

[MIT](LICENSE)
