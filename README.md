<p align="center">
  <img src="docs/images/syphongo-logo.png" alt="SyphonGo" width="360" />
</p>

<h1 align="center">Gemstone RO Discord Rich Presence</h1>

Lightweight, **read-only** Windows tray helper that reads your character's Basic Info panel via OCR and updates Discord Rich Presence for **SyphonPC (Gemstone RO)**.

`.NET 8` · `Windows 11` · `Windows.Graphics.Capture + OCR` · `Discord IPC`

---

## Note

Requires **Windows 11** (build `10.0.22000` or newer).

OCR works only with the **Legacy UI theme**, and only while **Basic Info** is **expanded**.

- Expanded: the title bar says `Basic Info`, the name and job are on the next line, and `BASE LV` / `JOB LV` are visible under the level circles.
- Collapsed: the title bar shows the character name, and those labels are hidden. The helper cannot read this layout.
- Keep the window in the top-left corner. The helper captures only that region.

---

## Showcase

|                                                                                                                                                                                                                                                                                                                      |                                                                                                                                                                                                               |
| -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Live Discord Rich Presence** ![Live Discord Rich Presence card showing SyphonPC version, IGN, Job, Level, timer, SG logo, and job badge](docs/images/discord-presence.png) Shows game version, IGN (or privacy mode), Job & Base/Job Lv., elapsed timer, job small-badge, rotating hover text, and action buttons. | **Captured Region (Top-Left Only)** ![Top-left 320x175 Basic Info panel crop from SyphonPC](docs/images/ocr-capture.png) Only the scaled `320×175` Basic Info box is captured and read every 5s.              |
| **Parchment Settings UI** ![Syphon-themed Settings window with toggles, masked Play Gemstone invite URL, and flavor text rotation interval](docs/images/parchment-settings-ui.png)                                                                                                                                   | **87 Job Small-Badges** ![Sample grid of Gemstone RO job badges displayed in Discord Rich Presence](docs/images/job-badges.png) Maps 89 job classes (Novice through 4th & Expanded jobs) from `Assets/jobs/`. |

---

## Safety & How It Works

- **Zero memory reading or injection** — no `ReadProcessMemory`, no DLL injection, no hooks, and no modified client files.
- **Minimal read-only surface** — captures only the top-left `Basic Info` UI panel (`320×175` scaled from `1919×1079`) via `Windows.Graphics.Capture` (with `PrintWindow` fallback), masks the blue level-ring pixels, and parses text locally with `Windows.Media.Ocr`.
- **Version detection from binary marker** — reads `SyphonPC.exe` bytes on disk once at startup to locate the `SyphonGo-PC/pc-` version string for the Discord activity title.
- **Direct local Discord IPC** — communicates exclusively over local `discord-ipc-0..9` named pipes.

```mermaid
flowchart LR
    Game["SyphonPC Window"] -->|"Top-left crop (320x175)"| OCR["Windows.Media.Ocr + BasicInfoParser"]
    OCR -->|"CharacterSnapshot"| Composer["ActivityComposer + Trackers"]
    Exe["SyphonPC.exe"] -->|"GameVersion.Read"| Composer
    Composer -->|"discord-ipc-0..9"| Discord["Discord Rich Presence"]
```

---

## Capabilities

- **Live Character Sync**: Parses `IGN`, `Job`, `Base Lv.`, and `Job Lv.` every 5 seconds while `SyphonPC` is visible; keeps last valid snapshot if minimized or temporarily obscured.
- **87 Job Badges**: Resolves class aliases (e.g. `ARCHBISHOP`, `WIND HAWK`, `DRAGON KNIGHT`) to uploaded Discord small-image badges and tooltips ([`JobIcons.cs`](GemstoneRoPresence/JobIcons.cs)).
- **60s Level-Up Moments**: Briefly celebrates Base or Job level-ups (`Just hit Base Lv 276!` / `Job Lv 60!`) in the Discord status line ([`LevelUpTracker.cs`](GemstoneRoPresence/LevelUpTracker.cs)).
- **Rotating Flavor Hover Text**: Cycles customizable Ragnarok flavor lines on the SG large-image tooltip at a configurable interval ([`FlavorRotation.cs`](GemstoneRoPresence/FlavorRotation.cs)).
- **Privacy & Buttons**: Toggle `Hide character name` (displays `Gemstone RO` instead of IGN) and `Join Discord` button alongside `Play Gemstone`. Paste your invite URL in Settings after logging in at `https://gemstonero.com/?module=referral` ([`ActivityComposer.cs`](GemstoneRoPresence/ActivityComposer.cs), [`SettingsForm.cs`](GemstoneRoPresence/SettingsForm.cs)).
- **Auto-Watcher & Tray Host**: `--watch` mode silently launches the tray helper when `SyphonPC` starts and exits when the game closes; right-click tray menu opens **Settings** or **Show console** ([`Program.cs`](GemstoneRoPresence/Program.cs), [`TrayHost.cs`](GemstoneRoPresence/TrayHost.cs)).

---

## Quick Start

Requires **.NET 8 SDK** and **Windows 11** (`10.0.22000.0+`) with a Windows OCR language pack (e.g. `en-US`).

```bash
# Run unit tests
dotnet test

# Build Release
dotnet build GemstoneRoPresence/GemstoneRoPresence.csproj -c Release

# Run helper (requires SyphonPC to be running; pass --debug to save last-crop.png)
dotnet run --project GemstoneRoPresence -- --debug

# Or run background watcher (auto-starts helper whenever SyphonPC launches)
dotnet run --project GemstoneRoPresence -- --watch
```

Runtime files are stored locally in `%LocalAppData%\GemstoneRoPresence\`:

- `settings.json` — live-reloaded preferences (`HideCharacterName`, `LevelUpMoment`, `FlavorText`, `FlavorIntervalMinutes`, `FlavorLines`, `JoinDiscordUrl`, `PlayGemstoneUrl`, `ShowJoinDiscordButton`)
- `last.json` — last valid `CharacterSnapshot`
- `presence.log` — timestamped OCR & Discord IPC log

---

## Project Map

- [`GemstoneRoPresence/Program.cs`](GemstoneRoPresence/Program.cs) — Entry point, `--watch` / `--debug` modes, startup registration, 5s polling loop
- [`GemstoneRoPresence/WindowCapture.cs`](GemstoneRoPresence/WindowCapture.cs) — `Windows.Graphics.Capture` & `PrintWindow` crop of the Basic Info panel
- [`GemstoneRoPresence/PanelReader.cs`](GemstoneRoPresence/PanelReader.cs) — Blue level-ring pixel masking, 4x upscaling, and `Windows.Media.Ocr`
- [`GemstoneRoPresence/BasicInfoParser.cs`](GemstoneRoPresence/BasicInfoParser.cs) — Spatial word-grouping parser for Name, Job, Base Level, and Job Level
- [`GemstoneRoPresence/GameVersion.cs`](GemstoneRoPresence/GameVersion.cs) — Extracts `SyphonPC` client version from the running executable
- [`GemstoneRoPresence/DiscordPresence.cs`](GemstoneRoPresence/DiscordPresence.cs) — Named-pipe Discord RPC client (`discord-ipc-0..9`)
- [`GemstoneRoPresence/ActivityComposer.cs`](GemstoneRoPresence/ActivityComposer.cs) — Builds Discord activity payload, privacy mode, badges, and buttons
- [`GemstoneRoPresence/JobIcons.cs`](GemstoneRoPresence/JobIcons.cs) — Job alias normalization and uploaded badge registry
- [`GemstoneRoPresence/SettingsForm.cs`](GemstoneRoPresence/SettingsForm.cs) — Custom parchment-themed WinForms settings dialog
- [`GemstoneRoPresence.Tests/`](GemstoneRoPresence.Tests) — xUnit tests covering parsing, presence composition, level-ups, settings, job icons, and UI layout
