import json, re
from pathlib import Path

root = Path(__file__).resolve().parent.parent
texts = set()
for path in (root / 'v2').rglob('*.cs'):
    if any(p in ('obj', 'bin') for p in path.parts) or 'Validation' in path.name or path.name in ('L10n.cs',):
        continue
    code = path.read_text(encoding='utf-8-sig')
    for match in re.finditer(r'@"(?:[^"]|"")*"|"(?:[^"\\]|\\.)*"', code):
        raw = match.group()
        if not re.search(r'[\u4e00-\u9fff]', raw): continue
        try:
            value = raw[2:-1].replace('""', '"') if raw.startswith('@') else json.loads(raw.replace('\\0', '\\u0000'))
            texts.add(value)
        except ValueError:
            pass
for row in (root / 'src/PluginOptions.txt').read_text(encoding='utf-8-sig').splitlines():
    parts = row.split('|')
    if len(parts) >= 5:
        texts.update((parts[0], parts[1], parts[3]))
        if parts[4].startswith('choice:'): texts.update(parts[4].split(':')[1:])
out = root / 'build/qa-2.2/localizable-source.json'
out.write_text(json.dumps(sorted(texts), ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps({'strings': len(texts), 'characters': sum(map(len,texts))}))
