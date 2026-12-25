# LumaPresence (by friendcodes)

LumaPresence is a lightweight Discord Rich Presence studio for Windows. It gives people a practical way to build, preview, save and switch rich presence profiles without editing configuration files by hand.

The app is local-first. Profiles and settings stay in the user's AppData folder, the source is readable C#, and the project builds against .NET Framework 4.8 with tools already included in Windows.

![LumaPresence main window](docs/screenshots/main-window.png)

## Highlights

- Simple mode for everyday use and a full editor for detailed profiles
- Content profiles for games, movies, anime, TV shows, visual novels, books, software and general activities
- Search and autofill from public media catalogues
- Live Discord-style preview
- Presets with favourites, colour tags, search and six sorting modes
- Large and small artwork, image links, buttons, party size and timestamps
- Season, episode, edition, chapter, platform and device fields
- Custom activity labels mapped to Discord's supported activity types
- Midnight, Graphite, Light and High Contrast themes
- Accent presets, custom accent colour and interface scaling
- Import and export for shareable preset files
- Start with Windows, tray support, automatic reconnect and a low CPU mode
- Automatic updates that download, verify and install a new version, then restart the app
- Keyboard shortcuts and full keyboard navigation
- Portable and installer packages created by GitHub Actions

## Simple mode

Simple mode keeps Presence, Presets and Settings visible and hides the advanced Artwork, Buttons, Timer and Import pages. Nothing is deleted. Switching back to full mode restores the complete toolset.

![Simple mode](docs/screenshots/simple-mode.png)

## Keyboard shortcuts

- `F1` opens Help
- `Ctrl+1` to `Ctrl+7` opens a page
- `Ctrl+Tab` and `Ctrl+Shift+Tab` move between pages
- `Ctrl+S` saves the current setup as a preset
- `Ctrl+Enter` sends the current presence to Discord
- `Tab` moves through controls. `Enter` or `Space` presses the focused button or switch

## Requirements

- Windows 10 or Windows 11
- .NET Framework 4.8
- Discord desktop, Discord PTB, Discord Canary or a compatible desktop client

## Updates

LumaPresence checks GitHub Releases for `friendcodes/LumaPresence` at startup. With "Install updates automatically" on, it downloads the matching package, checks its published checksum, replaces the files and starts again. Portable copies update in place. Installed copies run the setup silently. Turn the setting off if you prefer to be asked first.

## Build from source

1. Clone or download the repository.
2. Run `BUILD.bat`.
3. Find the portable build in `build`.

Visual Studio 2022 can also open `LumaPresence.sln` and build the Release configuration.

## Forks guidance

Forks should change the default `Repository` value in `BrandDefaults.cs` or set it in the app before publishing releases.

## Project structure

- `LumaPresence/` contains the WinForms application
- `installer/` contains the Inno Setup project
- `scripts/` contains validation and packaging tools
- `.github/workflows/` contains build and release automation
- `docs/` contains public documentation and screenshots
- `releases/` contains source snapshots and release metadata included with this bundle

## Data and privacy

Settings and presets are stored in `%AppData%\LumaPresence-FriendCodes`. Existing settings from earlier builds are copied there on first run. LumaPresence contacts Discord for Rich Presence, public catalogue services when search is used, and GitHub when update checks are enabled. It does not require a LumaPresence account.

## Contributing

Contributions are welcome. Keep changes focused, use clear names, avoid generated source files, and run `python scripts/validate-source.py` before opening a pull request. See [CONTRIBUTING.md](CONTRIBUTING.md) for the full workflow.

## Licence

LumaPresence is available under the licence in [LICENSE](LICENSE). Discord is a trademark of Discord Inc. LumaPresence is an independent project and is not affiliated with Discord Inc.
