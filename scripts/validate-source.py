from pathlib import Path
import re
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
ET.parse(root / 'LumaPresence' / 'LumaPresence.csproj')
ET.parse(root / 'LumaPresence' / 'App.config')
required = [
    root / 'LumaPresence' / 'UpdateService.cs',
    root / 'LumaPresence' / 'BrandDefaults.cs',
    root / 'installer' / 'LumaPresence.iss',
    root / 'Setup-GitHub.ps1',
    root / 'update-config.json',
    root / 'CROSS_PLATFORM.md',
    root / 'NOTICE.md',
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
    if path.is_file() and path.suffix.lower() in {'.cs','.md','.ps1','.yml','.yaml','.json','.iss','.txt'}:
        text = path.read_text(encoding='utf-8-sig')
        if '\u2014' in text or '—' in text:
            raise SystemExit('Em dash found: ' + str(path))
print('LumaPresence source validation passed.')
