from pathlib import Path
root=Path(__file__).resolve().parent.parent
zh='安装器单独保留自包含运行环境，临时解压后可独立运行，安装完成后不会复制到客户端目录。新增安装环境检查页，支持手动选择或一键下载缺失的 .NET 10、Windows App SDK、Visual C++ 与可选的 .NET 8；显示下载进度、已下载大小与速度，校验文件及微软签名后自动安装。支持取消下载、失败重试、重新检测及官网下载；不会强制重启电脑，卸载不删除系统共享运行环境。'
paragraphs={
'en-US':'The installer carries its own self-contained runtime in a temporary host, separate from the lightweight installed client. Its runtime page can download missing .NET 10, Windows App SDK, Visual C++ and optional .NET 8 components individually or together, showing progress, size and speed. Verified Microsoft installers run automatically after download. Cancellation, retry, rechecking and official download links are available. It never forces a restart or removes shared system runtimes during uninstall.',
'ja-JP':'インストーラー専用の自己完結型ランタイムを一時フォルダーに展開し、軽量なクライアントにはコピーしません。動作環境の画面で不足する.NET 10、Windows App SDK、Visual C++、任意の.NET 8を個別または一括でダウンロードでき、進捗・サイズ・速度を表示します。Microsoft署名などの検証後に自動でインストールします。中止・再試行・再確認・公式ダウンロードに対応し、PCの強制再起動や共有ランタイムのアンインストールは行いません。',
'ko-KR':'설치 프로그램은 전용 런타임을 임시 폴더에 포함하며 경량 클라이언트 폴더에는 복사하지 않습니다. 실행 환경 화면에서 누락된 .NET 10, Windows App SDK, Visual C++, 선택 사항인 .NET 8을 개별 또는 일괄 다운로드하며 진행률, 크기, 속도를 표시합니다. Microsoft 서명 등을 검증한 후 자동으로 설치합니다. 취소, 재시도, 다시 확인 및 공식 다운로드를 지원하며 강제 재시작하거나 공유 런타임을 제거하지 않습니다.'}
for file in ('v2/ReleaseHistory.txt','v2/UsageGuide.txt'):
 p=root/file;s=p.read_text(encoding='utf-8-sig')
 if zh not in s:
  if file.endswith('ReleaseHistory.txt'):s=s.replace('\n\n','\n\n'+zh+'\n',1)
  else:s=s.replace('# 安装启动器\n','# 安装启动器\n'+zh+'\n',1)
 s=s.replace('安装包不再重复附带这些运行环境；第三方插件与触屏组件继续保留。','客户端不再重复附带这些运行环境；安装器保留自身必需环境，第三方插件与触屏组件继续保留。')
 p.write_text(s,encoding='utf-8-sig')
p=root/'build/ReleaseNotes22.tsv';rows=p.read_text(encoding='utf-8-sig').splitlines();cols=rows[0].split('\t')
if cols[0]!='2.2':raise ValueError('Expected 2.2 release notes first')
for i,language in enumerate(paragraphs,1):
 if paragraphs[language] not in cols[i]:cols[i]+='\\n'+paragraphs[language]
rows[0]='\t'.join(cols);p.write_text('\n'.join(rows)+'\n',encoding='utf-8')
for language,name in [('en-US','english'),('ja-JP','japanese'),('ko-KR','korean')]:
 p=root/('v2/Assets/Locales/UsageGuide-'+name+'.txt');s=p.read_text(encoding='utf-8')
 if paragraphs[language] not in s:s+='\n# '+{'en-US':'Installer runtime downloads','ja-JP':'インストーラーの動作環境','ko-KR':'설치 프로그램 실행 환경'}[language]+'\n'+paragraphs[language]+'\n'
 p.write_text(s,encoding='utf-8')
print('Installer download and private host behavior documented in four languages.')
