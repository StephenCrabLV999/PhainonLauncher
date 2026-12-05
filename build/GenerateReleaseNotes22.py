from pathlib import Path
import re
root=Path(__file__).resolve().parent.parent
notes={}
for row in (root/'build/ReleaseNotes22.tsv').read_text(encoding='utf-8').splitlines():
    parts=row.split('\t')
    if len(parts)!=4: raise ValueError(parts[0])
    notes[parts[0]]=parts[1:]
headers=re.findall(r'^(\d[^\n]*?)\|(\d{4}-\d{2}-\d{2})', (root/'v2/ReleaseHistory.txt').read_text(encoding='utf-8-sig'),re.M)
for index,language in enumerate(('en-US','ja-JP','ko-KR')):
    content='\n\n'.join(version+'|'+date+'\n\n'+notes[version][index].replace('\\n','\n') for version,date in headers)+'\n'
    (root/('v2/Assets/Locales/ReleaseHistory-'+{'en-US':'english','ja-JP':'japanese','ko-KR':'korean'}[language]+'.txt')).write_text(content,encoding='utf-8')
print('Localized release notes: '+str(len(headers))+' versions × 3 languages.')
