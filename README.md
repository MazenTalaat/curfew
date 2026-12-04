# Curfew

A shutdown timer for Windows that doesn't look like a 2004 utility.

## Install

Double-click `dist\Curfew-Setup.exe` → **Install**.
Per-user install into `%LOCALAPPDATA%\Programs\Curfew` — no admin prompt. Adds a Start-menu entry,
an optional desktop shortcut and optional "start with Windows (in the tray)". Remove it from
**Settings › Apps › Curfew** like any other app. Running the setup again updates in place.

Needs the .NET Desktop Runtime 9 or newer (already on this PC).

## What it does

| Action      | How |
|-------------|-----|
| Shut down   | `shutdown /s /t 0` (+ `/f` with "Force apps to close") |
| Restart     | `shutdown /r /t 0` |
| Sleep       | `SetSuspendState` |
| Hibernate   | `SetSuspendState` — greyed out if hibernation is off on the PC |
| Sign out    | `shutdown /l` |
| Lock        | `LockWorkStation` |
| Screen off  | `SC_MONITORPOWER` (move the mouse to wake it) |
| Just remind | a "Time's up" popup, nothing else |

- **Countdown** or **At a time** (e.g. 23:30 — rolls over to tomorrow if that time has passed).
- **Heads-up popup** 60 s before, with *+10 min* and *Cancel*.
- **Tray icon** whose ring drains as time runs out; right-click for pause / +10 min / cancel /
  quick start. Closing the window while a timer runs keeps it going in the tray.
- Keeps the PC from idle-sleeping while a timer is pending, so the timer can't be "eaten".
- Light / dark / follow Windows (button in the title bar).
- Taskbar button shows progress; window title shows the time left.

### Keyboard

| Key | |
|---|---|
| Scroll / ↑ ↓ on a number | adjust (Shift = ×5) |
| Enter | start |
| Space | pause / resume |
| Esc | cancel |

## Build

```powershell
.\build.ps1          # → dist\Curfew-Setup.exe
```

`tools\make_icon.py` regenerates the icon (needs Pillow).

Settings live in `%APPDATA%\Curfew\settings.json`.
