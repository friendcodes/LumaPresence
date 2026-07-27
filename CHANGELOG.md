# Changelog

## 2.4.0

### Changed
- Rebranded the application and repository from the former CustomRP identity to LumaPresence.
- Added explicit acknowledgement of Discord CustomRP by maximmax42.
- Removed em dashes and decorative emoji characters from project text.
- Named the release installer as a Windows Universal Setup EXE for all supported Windows architectures.

## 2.3.0

### Added
- Runtime application-name and publisher customisation, with kitazilla as the first-install publisher default.
- Optional publisher-credit visibility while preserving About, version, licence and open-source notices.
- One-command GitHub repository setup through `Setup-GitHub.ps1`.
- Configurable GitHub update feed, signed-release support, SHA-256 checksums and universal Windows installer metadata.
- CPU/RAM benchmark script and factual efficiency metrics.
- Cross-platform CI validation and an honest native macOS/Linux porting plan.

### Changed
- Installer now registers publisher, support and update URLs and creates an explicit Start Menu uninstaller.
- Release workflow supports optional Authenticode signing and publishes portable ZIP, Setup EXE and checksums.

## 2.2.0

### Added
- Midnight, Graphite, Light and High contrast themes, custom accent colour and UI scaling.
- Preset filtering, sorting and favourites.
- Non-blocking GitHub Releases update checks.
- Automated portable ZIP and Inno Setup release publishing.

### Changed
- Autofill now runs on Enter by default; automatic search is opt-in.
- Search workers use the shared thread pool and HTTP connections are reused.
- Configuration writes are atomic and retain a recovery backup.
- Diagnostic logs are limited to 2 MB/day and retained for 14 days.
- Per-monitor V2 DPI awareness is enabled.
