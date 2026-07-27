# LumaPresence - lightweight Discord Rich Presence

A polished Windows desktop client for creating Discord Rich Presence profiles without manually managing asset keys. It includes presets, favourites, metadata search, direct Discord IPC, themes, diagnostics, update checking and release automation.

> **Current native platform:** Windows 10/11 with .NET Framework 4.8. See [CROSS_PLATFORM.md](CROSS_PLATFORM.md) for the honest macOS/Linux porting plan.

## Origin and acknowledgement

LumaPresence was inspired by [Discord CustomRP by maximmax42](https://github.com/maximmax42/Discord-CustomRP). LumaPresence is an independent rebrand and continued implementation with a redesigned interface, direct IPC fallback, metadata tools, presets, themes, performance controls and automated distribution. The original project and its contributors are acknowledged with thanks.

## Efficiency by design

These are architecture-backed reductions, not invented benchmark numbers:

| Optimisation | Result |
|---|---:|
| Hidden/minimised preview clock | **100% of preview timer wake-ups eliminated** while hidden |
| Low CPU clock mode | **67% fewer clock wake-ups** - from once per second to once every three seconds |
| Enter-first metadata search | **100% of automatic search requests eliminated while typing** until the user presses Enter |
| Reconnect backoff | At the 60-second ceiling, **up to 91.7% fewer reconnect attempts** than retrying every five seconds |
| Idle connection polling | **Zero steady-state application polling loops**; transport work is event-driven |
| Diagnostic storage | Bounded to approximately **28 MB maximum**: 2 MB per daily log x 14-day retention |
| Search execution | Uses the shared thread pool instead of creating a dedicated OS thread for each lookup |
| Configuration writes | Atomic replacement plus a recovery backup prevents half-written settings files |

For real figures from your own PC, build the app and run:

```powershell
.\scripts\benchmark.ps1 -Launch -Seconds 60
```

It records average CPU usage, average working set and peak working set in `scripts/benchmark-result.json`. Publish measured results alongside the machine specification rather than claiming universal hardware numbers.

## Features

- DiscordRPC library transport, direct named-pipe IPC and arRPC WebSocket fallback.
- Enter-first search across IMDb, TVmaze, MyAnimeList, VNDB and Apple Music.
- Named presets with filtering, sorting, favourites, import and export.
- Midnight, Graphite, Light and High Contrast themes.
- Custom accent colour and 85-150% UI scaling.
- Custom activity labels and configurable import templates.
- Tray mode, startup registration, automatic reconnect and low-CPU mode.
- Optional GitHub Releases update checks that never block startup.
- Atomic settings, bounded logs and crash diagnostics.
- Custom application and publisher names. The first-install publisher defaults to **kitazilla**.
- Publisher credit can be hidden while the **About menu always remains available** with version, licence and open-source notices.

## One-command GitHub setup

Open PowerShell in the extracted project folder and run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\Setup-GitHub.ps1
```

The script:

1. Installs Git and GitHub CLI with `winget` if needed.
2. Opens GitHub browser authentication once.
3. Applies your application name, publisher and update repository.
4. Initialises Git, commits the project and creates or connects the repository.
5. Enables Issues, security alerts and useful repository topics.
6. Pushes `main` and a `v2.4.0` tag.
7. Starts the release workflow automatically.

Custom example:

```powershell
.\Setup-GitHub.ps1 `
  -RepositoryName "MyPresenceApp" `
  -AppName "My Presence" `
  -PublisherName "my-github-username" `
  -Visibility public `
  -Version "2.4.0"
```

No GitHub Actions secrets are required for unsigned builds.

## Windows packages

Every version tag creates:

- `*-Windows-Portable.zip` - no installation required.
- `*-Windows-Universal-Setup.exe` - installer EXE for every supported Windows architecture.
- `SHA256SUMS.txt` - release integrity hashes.

The installer:

- Registers the application in **Settings -> Apps -> Installed apps**.
- Creates Start Menu shortcuts and an optional desktop shortcut.
- Stores publisher, support and update URLs.
- Generates a proper uninstaller at `unins000.exe`.
- Supports unattended deployment:

```powershell
LumaPresence-2.4.0-Windows-Universal-Setup.exe /VERYSILENT /NORESTART
```

User settings and presets are deliberately retained when uninstalling, preventing accidental data loss.

## Code signing

Unsigned builds work but Windows SmartScreen may warn until reputation develops. For professional distribution, add these repository secrets:

- `WINDOWS_CERTIFICATE_BASE64` - base64-encoded `.pfx` certificate.
- `WINDOWS_CERTIFICATE_PASSWORD` - its password.

The workflow signs the EXE and installer automatically when both are available. See [SIGNING.md](SIGNING.md).

## Updating

`update-config.json` controls the GitHub owner, repository, release channel, installer filename pattern and silent arguments. `Setup-GitHub.ps1` writes the correct owner and repository automatically.

At startup, the app checks GitHub Releases on a background thread. When a newer version exists, it asks before opening the verified release page. It never silently downloads or executes an update without explicit user or administrator action.

## Local build

### Simplest build

```powershell
.\BUILD.bat
```

### Visual Studio / MSBuild

Requirements: Visual Studio 2022 Build Tools and the .NET Framework 4.8 developer pack.

```powershell
msbuild LumaPresence.sln /p:Configuration=Release /p:Platform="Any CPU"
```

## Repository structure

```text
LumaPresence/                 WinForms application source
installer/LumaPresence.iss    Installer and uninstaller definition
scripts/                  Validation, benchmarking and release checks
.github/workflows/        CI, packaging and release automation
Setup-GitHub.ps1          Minimal-interaction repository setup
update-config.json        Runtime update feed configuration
CROSS_PLATFORM.md         Native macOS/Linux plan and current support
SUPPORTED_RELEASES.md     Exact package and architecture support
NOTICE.md                 Original-project acknowledgement
SIGNING.md                Windows signing instructions
SECURITY.md               Security reporting policy
CHANGELOG.md              Release history
```

## Data location

Settings, presets and diagnostics are stored in:

```text
%AppData%\LumaPresence-Kitazilla
```

The stable path preserves compatibility if the displayed application or publisher name changes.

## Licence and attribution

See [LICENSE](LICENSE). Discord is a trademark of Discord Inc.; this project is not affiliated with or endorsed by Discord. The About window retains version, licence and open-source notices even when the optional publisher credit is disabled.

