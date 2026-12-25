# Bundled release files

This folder holds release metadata for LumaPresence. The GitHub release workflow builds the Windows portable package and installer when a `v*` tag is pushed to `friendcodes/LumaPresence`. Published binary names follow the patterns expected by the automatic updater:

- `LumaPresence-v1.1.0-portable.zip`
- `LumaPresence-v1.1.0-setup.exe`
- `LumaPresence-v1.1.0-setup.exe.sha256`
- `LumaPresence-v1.1.0-portable.zip.sha256`

The updater checks the published SHA-256 file before it installs an update.
