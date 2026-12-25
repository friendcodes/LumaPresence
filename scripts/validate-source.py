from pathlib import Path
import re
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
ET.parse(root / 'LumaPresence' / 'LumaPresence.csproj')
ET.parse(root / 'LumaPresence' / 'App.config')
required = [
    root / 'LumaPresence' / 'BrandDefaults.cs',
    root / 'installer' / 'LumaPresence.iss',
    root / 'app-catalog.json',
]
for path in required:
    if not path.exists() or path.stat().st_size == 0:
        raise SystemExit('Missing required file: ' + str(path))
for path in (root / 'LumaPresence').glob('*.cs'):
    text = path.read_text(encoding='utf-8-sig')
    if re.search(r'\}\s*=\s*[^;]+;', text):
        raise SystemExit('C# 6 auto-property initializer is incompatible with BUILD.bat: ' + str(path))
    if '$"' in text or 'nameof(' in text:
        raise SystemExit('Newer C# syntax is incompatible with BUILD.bat: ' + str(path))
for path in root.rglob('*'):
    if path.is_file() and path.suffix.lower() in {'.cs','.md','.ps1','.yml','.yaml','.json','.iss','.txt','.bat'}:
        text = path.read_text(encoding='utf-8-sig')
        if '\u2014' in text or '—' in text:
            raise SystemExit('Em dash found: ' + str(path))
        # AppState.cs keeps the old folder name only to migrate existing settings.
        if 'kitazilla' in text.lower() and path.name not in ('validate-source.py', 'AppState.cs'):
            raise SystemExit('Old author name found: ' + str(path))
print('LumaPresence source validation passed.')
