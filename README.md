# Silent Progress

**An extremely minimalist goal overlay for Windows.** It keeps the few goals that
matter visible on your desktop while you work: no accounts, no cloud, no AI, no bloat.

<p align="left">
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%2010%2F11-0078D6?logo=windows&logoColor=white">
  <img alt=".NET" src="https://img.shields.io/badge/.NET%208-WPF-512BD4?logo=dotnet&logoColor=white">
  <img alt="Language" src="https://img.shields.io/badge/C%23-100%25-239120?logo=csharp&logoColor=white">
  <img alt="License" src="https://img.shields.io/badge/license-MIT-green">
</p>

> **Install:** [Microsoft Store](https://apps.microsoft.com/detail/9nchl1x2psks) &nbsp;·&nbsp; **Build from source:** [see below](#build-from-source)

![Silent Progress overlay on the desktop](marketing/store-screenshots-final/01-goals-without-the-noise.png)

## Why it exists

Most productivity apps grow into dashboards, databases, and AI assistants. To check
a goal you open another tab, log into another account, and scroll past another feed.
Silent Progress does the opposite: a small translucent panel lives quietly on your
desktop showing only your active goals and their progress. It is a persistent visual
reminder, not a task manager, by design.

- **Local-first.** Every goal lives in a single JSON file on your machine. No account, no server, no telemetry.
- **Calm by design.** A translucent panel with light/dark themes, adjustable opacity, and subtle animation.
- **Always there, never in the way.** Drag it anywhere, pin it on top, or hide it with a global hotkey.
- **Native.** A real C#/.NET 8 WPF application, not a web wrapper.

## Screenshots

| Goals without the noise | Adjust appearance & behavior |
| --- | --- |
| ![Overview](marketing/store-screenshots-final/01-goals-without-the-noise.png) | ![Customization](marketing/store-screenshots-final/02-adjust-appearance-opacity-and-desktop-behavior.png) |

| Track progress across work and life | Keep long-term goals visible |
| --- | --- |
| ![Progress](marketing/store-screenshots-final/03-track-progress-across-work-and-life.png) | ![Long-term](marketing/store-screenshots-final/04-keep-long-term-goals-visible-without-clutter.png) |

## Features

- Translucent, always-available goal panel that animates in and stays out of the way
- Inline editing of goal names and step counts, no dialogs
- Step-based progress with live percentage
- Add, edit, delete, and quick one-tap progress updates
- Pin toggle for always-on-top behavior
- System tray integration with `Ctrl+Alt+G` global show/hide hotkey
- Minimalist light and dark themes with adjustable opacity
- Remembers goals, theme, pin state, and panel position between sessions
- **Opt-in** "start with Windows": off by default, never silently enabled
- Single-instance protection: a second launch re-activates the existing window

## Architecture

A native Windows desktop app built on **C# / .NET 8 / WPF (XAML)**. State is
persisted locally as JSON; there is no backend.

```
src/AmbientGoals/
├── App.xaml(.cs)          # Single-instance guard, activation signaling, lifecycle
├── MainWindow.xaml(.cs)   # Overlay UI, tray integration, global hotkey, animations
├── Models/
│   ├── AppState.cs        # Root persisted state
│   ├── AppSettings.cs     # Theme, opacity, pin, startup preference
│   └── GoalItem.cs        # A single goal + step progress
├── Services/
│   ├── StateStore.cs      # Load/save %APPDATA%\AmbientGoals\state.json
│   ├── StartupManager.cs  # Registry-authoritative "start with Windows"
│   └── ThemePalette.cs    # Light/dark palettes
└── Packaging/Store/       # MSIX manifest + Store visual assets
```

Goal data is stored at `%APPDATA%\AmbientGoals\state.json`.

## Engineering decisions

A few problems that were more interesting than they look:

- **Opt-in startup, registry as the source of truth.** On launch the app treats the
  actual Windows startup entry as authoritative rather than a saved boolean, so a
  stale `StartWithWindows = true` can never silently recreate an entry the user
  removed in Task Manager. The entry is only ever written when the user explicitly
  toggles it.
- **Single-instance protection.** A per-user/session named mutex ensures only one
  overlay, tray icon, and hotkey registration exist. A second launch signals the
  running instance to show and activate itself, even when it's hidden in the tray,
  then exits before constructing any UI, with a short handoff window to cover the
  case where the original process is already exiting.
- **Two startup mechanisms, one behavior.** The Store/MSIX build uses a manifest
  Windows startup task; the standalone build uses the `HKCU...\Run` registry key.
  Both are disabled by default and both read back Windows' resulting state.
- **Local-only by choice.** No account system or sync was the point, not a shortcut;
  it keeps the app private, offline, and instant.

## Install

**Microsoft Store (recommended):** [Silent Progress](https://apps.microsoft.com/detail/9nchl1x2psks). Store
distribution is signed by Microsoft, installs cleanly, and updates automatically.

## Build from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download) on Windows 10/11.

```powershell
git clone https://github.com/henockasmare/silent-progress.git
cd silent-progress
dotnet build src/AmbientGoals/AmbientGoals.csproj
dotnet run --project src/AmbientGoals/AmbientGoals.csproj
```

To produce a self-contained release build:

```powershell
./Build-Release.ps1
```

To build the unsigned x64 Microsoft Store package (requires a Windows 10/11 SDK with
`MakeAppx.exe`):

```powershell
./Build-StorePackage.ps1
```

This publishes a Release `win-x64` build, stages the MSIX manifest and visual assets,
validates the package structure, and produces an upload archive at
`dist/Store/SilentProgress_0.1.0.0_x64.msixupload`. The inner MSIX is intentionally
unsigned; the Microsoft Store applies the production signature tied to the reserved
Partner Center identity.

## License

[MIT](LICENSE) © 2026 Henock Asmare
