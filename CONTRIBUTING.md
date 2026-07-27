# Contributing

Thanks for helping improve LumaPresence.

## Development setup

- Windows 10 or 11
- Visual Studio 2022 with .NET desktop development, or the compiler included with .NET Framework 4.8
- Python 3 for source validation
- Inno Setup 6 only when testing the installer

## Workflow

1. Create a focused branch.
2. Keep classes small and names descriptive.
3. Preserve compatibility with C# 7.3 and .NET Framework 4.8.
4. Run `python scripts/validate-source.py`.
5. Build with `BUILD.bat`.
6. Test Discord connection, saving, loading, simple mode and the updated screen.
7. Describe behaviour changes in the pull request.

Do not commit personal application IDs, API keys, tokens or generated AppData files.
