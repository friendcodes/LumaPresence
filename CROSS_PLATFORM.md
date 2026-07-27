# Platform support

| Platform | Status | Distribution |
|---|---|---|
| Windows 10/11 x86 and x64 | Supported | Windows Universal Setup EXE and portable ZIP |
| Windows 11 ARM64 | Supported through Windows x64 emulation | Windows Universal Setup EXE and portable ZIP |
| macOS Intel / Apple Silicon | Native port required | Source and CI validation only |
| Linux x64 / ARM64 | Native port required | Source and CI validation only |

The current application uses Windows Forms, .NET Framework 4.8, Windows named pipes, the Windows registry and a Windows notification icon. A renamed EXE, Wine wrapper or fake DMG/AppImage would not be a reliable native application.

## Correct native porting plan

1. Extract profiles, JSON, search, templates and IPC framing into a modern `LumaPresence.Core` library.
2. Replace WinForms with Avalonia UI.
3. Add per-platform startup, tray, update and Discord IPC path services.
4. Publish self-contained `win-x64`, `win-arm64`, `osx-x64`, `osx-arm64`, `linux-x64` and `linux-arm64` builds.
5. Package and sign with MSIX/Inno Setup, notarised DMG/PKG, and AppImage/DEB/RPM.

The included workflow publishes only truthful Windows binaries. macOS and Linux runners validate repository portability without pretending the WinForms build is native.
