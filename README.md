# Shpargalka — hotkey cheat sheets for Windows

Press a hotkey and a picture of your cheat sheet pops up on top of everything: keyboard shortcuts, git commands, formulas, anything. Release the keys (or press again) and it is gone. It never steals focus, so you keep typing where you were.

## Download

Get `Shpargalka-<version>-win-x64.zip` from [Releases](../../releases), unzip it and run `Shpargalka.exe`. Nothing to install, no .NET needed. Settings are kept in a `data` folder next to the exe, so you can carry it on a USB stick.

Windows may say “Unknown publisher” (the exe is not code-signed): click **More info → Run anyway**.

## Features

- **Hold** mode (visible while you hold the keys) and **toggle** mode (press to show, press again to hide), several hotkeys per sheet.
- Add images from a file, by drag and drop, or paste a screenshot with **Ctrl+V**; crop them in the app.
- Place each sheet with the mouse: any position, any size, any monitor.
- Several pages per sheet, turned with **← →** while you hold the hotkey.
- Per-app rules: one hotkey can show the VS Code sheet in VS Code and the Photoshop sheet in Photoshop.
- Semi-transparent and click-through by default; fade in/out; a weekly “peeks” counter to see what you still look up.
- Lives in the system tray, starts with Windows if you want.

## Build from source

Requires the .NET 10 SDK. `build.ps1` runs the tests and builds a single-file exe into `dist\`.
