# EFT ESP

A Windows x64 .NET 8 desktop application with a WinForms loader and DirectX overlay.

## Build

Run `Build-Release.ps1` from the repository root. It publishes a self-contained `win-x64` executable and copies the runtime data files next to it.

Requirements: .NET 8 SDK, Windows, and network access for NuGet restore on first build.

## Project layout

- `src/TarkovEsp` — application, process memory, game data readers, overlay, and rendering code
- `data/config.json` — runtime feature and appearance settings
- `data/offsets.json` — versioned offset data consumed by the reader
- `reference` — source reference for the checked-in offset set

Build outputs, Visual Studio state, runtime logs, and local build hash files are excluded by `.gitignore`.
