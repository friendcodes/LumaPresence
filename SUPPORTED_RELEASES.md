# Supported release packages

## Windows

The current native application supports Windows only.

| Architecture | Support | Release EXE |
|---|---|---|
| Windows x86 | Native .NET Framework AnyCPU execution | `LumaPresence-<version>-Windows-Universal-Setup.exe` |
| Windows x64 | Native .NET Framework AnyCPU execution | `LumaPresence-<version>-Windows-Universal-Setup.exe` |
| Windows ARM64 | Windows x64 emulation | `LumaPresence-<version>-Windows-Universal-Setup.exe` |

The same universal installer EXE is intentionally used for all supported Windows architectures. It detects the host through Windows and installs the AnyCPU application and required files. A portable ZIP and SHA-256 checksum file are also included in each release.

## macOS and Linux

macOS and Linux are not currently supported application platforms, so the release workflow does not publish misleading EXE, DMG, AppImage, DEB or RPM files for them. The native porting requirements are documented in `CROSS_PLATFORM.md`.
