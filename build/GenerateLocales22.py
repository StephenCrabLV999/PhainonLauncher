import json, re, zipfile
from pathlib import Path

root = Path(__file__).resolve().parent.parent
maps = {code: {} for code in ('en-US', 'ja-JP', 'ko-KR')}
for number, row in enumerate((root/'build/Locales22.tsv').read_text(encoding='utf-8-sig').splitlines(), 1):
    if not row or row.startswith('#'): continue
    parts = row.split('\t')
    if len(parts) != 4: raise ValueError(f'Expected four columns at row {number}: {parts}')
    source = parts[0].replace('\\n','\n').replace('\\r','\r')
    for code, value in zip(maps, parts[1:]):
        value = value.replace('\\n','\n').replace('\\r','\r')
        if not value: raise ValueError(f'Empty translation at row {number}')
        if sorted(re.findall(r'\{\d+\}',source)) != sorted(re.findall(r'\{\d+\}',value)):
            raise ValueError(f'Placeholder mismatch at row {number} for {code}')
        maps[code][source] = value
with zipfile.ZipFile(root/'src/WishArtwork.zip') as archive:
    items = json.loads(archive.read('catalog.json'))['items']
    for item in items:
        names=item.get('names',[])
        if names:
            # The existing catalog deduplicates identical localized names. For example,
            # Xingqiu is [Chinese/Japanese, English, Korean], so fixed indexes lose entries.
            english=next((name for name in names[1:] if re.search(r'[A-Za-z]',name)),names[0])
            korean=next((name for name in names[1:] if re.search(r'[\uac00-\ud7af]',name)),names[0])
            japanese=next((name for name in names[1:] if name not in (english,korean)),names[0])
            for code,value in [('en-US',english),('ja-JP',japanese),('ko-KR',korean)]:
                maps[code].setdefault(names[0],value)
folder=root/'v2/Assets/Locales'; folder.mkdir(parents=True, exist_ok=True)
for code, values in maps.items():
    (folder/({'en-US':'english','ja-JP':'japanese','ko-KR':'korean'}[code]+'.json')).write_text(json.dumps(values,ensure_ascii=False,indent=2),encoding='utf-8')
audit=root/'build/qa-2.2/localizable-source.json'
source=json.loads(audit.read_text(encoding='utf-8')) if audit.exists() else []
missing=[text for text in source if text not in maps['en-US']]
(root/'build/qa-2.2').mkdir(parents=True,exist_ok=True)
(root/'build/qa-2.2/untranslated-source.json').write_text(json.dumps(missing,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'keys':len(maps['en-US']),'unmapped_literals':len(missing)}))
