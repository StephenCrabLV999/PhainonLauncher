from pathlib import Path
import re

root=Path(__file__).resolve().parent.parent
history=root/'v2/ReleaseHistory.txt'
current=history.read_text(encoding='utf-8-sig')
entry='''2.2|2026-12-05

主程序和插件改用系统安装的兼容运行环境，移除安装目录内重复携带的 .NET 与 Windows App SDK 运行库；新增独立环境检查入口，缺少组件时可打开官方下载页并重新检测。升级按安装清单清理废弃运行库，保留原有插件与个人数据。
新增简体中文、英文、日文、韩文及跟随系统选项，本地化界面、控件、动态提示、游戏与物品名称、使用说明和更新信息，适配不同语言字体与长文本。
主页按游戏检测启动中与运行中状态，运行期间禁用重复启动并调整按钮文字和图标；计时中的时长组件显示绿色状态点，计时关闭后仍可识别运行中的游戏。
设置和五步首次引导新增启动游戏后的窗口行为：保持窗口、最小化到任务栏或隐藏到托盘，并可选择游戏结束后恢复窗口。仅在确认实际游戏进程后应用，不退出启动器或中断计时。
新增数据与存储设置，可自定义并迁移缓存目录，管理每日自动备份及保留份数，导出和恢复完整个人数据；包含星铁补录、抽卡、时长、插件预设与自定义背景。导入前自动备份，支持记录合并、重复导入去重及保留本机路径。
修正原神抽卡同步对官方历史页面域名、缓存布局、大文件及不同编码的兼容，并验证候选授权；原神增加官方历史链接同步入口，失败时保留已有记录。

'''
if not current.startswith('2.2|'): history.write_text(entry+current,encoding='utf-8-sig')
guide=root/'v2/UsageGuide.txt'; text=guide.read_text(encoding='utf-8-sig')
start='''# 运行条件与语言
2.2 使用系统安装的 .NET 10 x64 和兼容的 Windows App SDK 2.2 Runtime，原神／星铁的原插件另需 .NET 8 x64。安装包不再重复附带这些运行环境；第三方插件与触屏组件继续保留。
启动入口会先检查必要环境，未满足时显示官方下载链接和重新检测按钮；只缺少可选插件环境时可以进入启动器，使用原插件前需补齐对应环境。不要安装 x86 版本代替 x64。
首次运行根据系统选择语言，可使用简体中文、English、日本語或 한국어。在设置的语言与运行环境中更改语言，重启后完整应用；切换语言不改写抽卡记录和其他数据。
# 首次配置引导
首次安装或升级到 2.2 时显示五步引导，旧设置自动回填：运行条件、游戏与路径、基础偏好、外观布局、快捷键教学。游戏未安装时可以留空路径；普通设置和教学可以跳过。
基础偏好同时提供开机自启动、计时、极简模式、游戏启动后的窗口行为与游戏结束后的窗口恢复选项。外观预览使用与主页相同的图标尺寸和间距；快捷键演示不会启动真实游戏。
完成后进入主页，按公告偏好展示 2.2 更新说明。在设置的版本与帮助中可重新打开引导。
'''
text=re.sub(r'^# 首次配置引导\n.*?(?=# 安装启动器)',start,text,count=1,flags=re.S)
text=re.sub(r'2\.1\.1 支持 Windows 10[^\n]*\n','2.2 支持 Windows 10 2004（19041）及以上与 Windows 11 x64。先由环境检查入口确认运行条件，再使用原生 WinUI 3 安装界面。安装和更新保留个人数据，按安装清单移除旧版重复运行库。\n',text,count=1)
text += '''\n# 游戏运行状态与窗口行为
游戏实际运行时，主页开始按钮显示运行中并禁用，图标同步变化；启动中也不能重复点击。通过其他启动器启动的同路径游戏也能识别。游戏退出后自动恢复开始按钮，运行状态与计时开关独立。
设置 → 启动与托盘 → 游戏启动后，可选择保持窗口、最小化到任务栏或隐藏窗口并收进托盘；后两项继续运行启动器和计时。游戏结束后恢复窗口仅恢复因该选项自动收起的窗口，默认关闭。
时长组件内部的绿色小点表示当前游戏正在累计时长，暂停计时后隐藏。最小化按钮仍仅缩至任务栏，关闭按钮继续遵循原来的关闭偏好。
# 缓存目录与完整备份
设置 → 数据与存储可打开、修改缓存目录或恢复默认。自选位置会使用其下的 PhainonLauncherCache 文件夹；可迁移现有缓存，重启后使用新位置，迁移时保留旧文件。缓存不包含应长期保留的抽卡、时长和设置。
自动备份在每天首次打开时执行，可修改备份位置与保留份数。导出全部数据生成 .phainonbackup 文件，包含设置、预设、抽卡记录、星铁本地补录与校正、游玩时长和软件保存的自定义背景与图标。它与普通抽卡导出不同，普通抽卡导出仍不包含星铁手动补录。
导入前校验文件并自动备份现有数据；可合并记录并保留当前设置，或覆盖备份中的数据，还可保留本机游戏与存储路径。重复合并不会重复计入同一记录或同一时长区间；完成后重新启动。游戏与插件会话运行时先结束会话再导入。
备份不包含游戏本体、游戏目录中的截图、可重建缓存和临时授权。备份文件包含个人记录，请自行妥善保存。
'''
# Make repeated builds idempotent for the appended 2.2 sections.
marker='\n# 游戏运行状态与窗口行为'; first=text.find(marker)
if first>=0:
    again=text.find(marker,first+1)
    if again>=0: text=text[:again]
guide.write_text(text,encoding='utf-8-sig')

docs={
'en-US': '''# Requirements and language
Version 2.2 uses a compatible system-installed .NET 10 x64 Runtime and Windows App SDK 2.2 Runtime. The original Genshin/Star Rail plugins also need .NET 8 x64. The launcher no longer carries private copies of these runtimes. Plugin and TouchUI components are retained.
The lightweight startup check works even when the main runtimes are missing. Use Official download, install the matching x64 version, and Check again. Missing optional plugin dependencies do not prevent basic launcher access.
Choose Simplified Chinese, English, Japanese, Korean or Follow system in the guide or Settings → Language & runtimes. Restart after changing the saved language. Records remain unchanged.
# Setup guide
Five steps cover requirements, games and paths, basic preferences, appearance and shortcut practice. Existing preferences are filled in. Paths can stay empty for games you have not installed. You can skip optional setup and practice.
Basic preferences include startup, tracking, minimal mode and window behavior after launching or exiting a game. The layout preview shares the actual icon sizes and spacing. Shortcut practice never launches a real game. Run the guide again from Version & help.
# Install and uninstall
Targets Windows 10 2004 (19041) or later and Windows 11 x64. The installer checks prerequisites before opening its WinUI interface. A drive root becomes a PhainonLauncher folder automatically. Choose desktop and Start menu shortcuts, startup and tray preferences.
Updates preserve personal data and remove obsolete files owned by the old installation. If the launcher is running, the installer asks before requesting its exit. Uninstall from setup, Settings → Version & help, or Windows Apps. Keeping personal data is enabled by default. Games and their screenshots are retained.
# Games and paths
Use Settings → Game paths. Supported executables include YuanShen.exe/GenshinImpact.exe, StarRail.exe, ZenlessZoneZero.exe and PetitPlanet.exe. Select a game on Home and start it. The displayed game version comes from local game metadata.
The action menu beside Start game provides quick game settings, a desktop shortcut to that game's page and screenshots. Quick FPS, resolution and mobile UI settings share the plugin configuration; launch-only changes apply next time.
# Petit Planet FPS
Set PetitPlanet.exe in its game settings. FPS unlock is off by default. Choose a target from 1 to 1000; 1000 is an effectively uncapped target, subject to hardware and load. Keep-running mode maintains the target each second until the game exits; one-shot mode exits after writing.
Launch from Home. The tool requests administrator authorization when needed and waits for the game. Canceling authorization or a tool failure leaves the game running. Actual in-game FPS compatibility has not been tested on this development machine.
# All games and layout
All games is available from the Home icon row. Show on Home controls visibility across supported pages while preserving records and background tracking. Cards show local version, location, last played time, size and an Open folder action. Size scans are cancellable and skip directory links.
Home layout settings control left/right launch area, icon size and spacing, with a matching preview. Reset restores the right-side launch area, size 40 and spacing 10. Long playtime labels expand to fit. Double-click a game icon for its plugin or game settings.
# Game state and window behavior
The launch button is disabled while the game is starting or running, with a matching status and icon. Games started externally are detected by process identity and path. The button returns when the game exits. Tracking can be disabled independently.
Settings → Startup & tray → After launching a game offers Keep window open, Minimize to taskbar and Hide window to tray. The launcher and tracking stay running. Restore window when the game exits only affects a window automatically minimized or hidden by this setting. Both preferences are also in setup. The standard minimize button still uses the taskbar.
The green dot inside the Home playtime button means time is currently being recorded. It disappears when tracking stops.
# Playtime
Each game has independent totals, sessions, daily averages and charts. Choose recent days, weeks or months. Daily reset time accepts hours/minutes with midnight and 4 AM presets. Sleep is excluded. Turning tracking off keeps history and does not backfill paused time.
Choose whether each game's playtime is shown on Home. Latest session opens the session list in a dialog. Minimal mode can continue tracking without loading the statistics page.
# Screenshots
Open screenshots from the Home action menu. Images are grouped by date, newest first. Select a thumbnail to view it, use left/right navigation and return to the same scroll position. Open screenshot folder accesses the game's ScreenShot directory; the viewer can also open the image in the system app. The album is not loaded in minimal mode.
# Plugins and mobile UI
Enable the relevant game's plugin master switch. Per-option dependency rules disable incompatible settings. FPS can be 1–720 or unlimited. Supported live settings are sent when saving; other changes require a new game session.
Mobile UI uses a separate opt-in component for Genshin and Star Rail. Launch from Home after enabling it. It stays off when disabled. A launch failure disables that game's switch and records a reason; enabling it again asks for confirmation.
Mobile resolution presets affect only the next mobile session and preserve the desktop configuration. Manage multiple presets with names and width/height, then save. Cancel discards edits. Reorder sections and individual options using Edit order; each game and General keeps its own order.
# Pull analysis
Choose Genshin Impact or Honkai: Star Rail and an account UID. Open the official in-game history and browse a few pages before syncing. For Star Rail, fully exit the game to save its cache. Both games accept an official history URL as a fallback. URLs contain temporary credentials; do not share them.
JSON import supports Genshin UIGF 2.x–4.x and Star Rail UIGF 4.x/legacy SRGF. Records merge by account and record ID. Export current UID includes official records only. A failed sync preserves existing data; unavailable older history cannot be recreated by the server.
Filter by date, banner, rarity and item type. Grouped banners keep separate categories. Charts include lines, bars and cards; no pagination is needed for the record list. Lines separate 4-star/5-star quantities and pulls on different axes. Hover to inspect a month, click to pin it and double-click to unpin. Gold and purple indicate rarity; NEW marks first acquisition within available history.
Pity uses all saved records from the same banner category, even across months. Pending pity appears with a question mark. Limited/standard breakdown and eligible 50/50 win rates follow the game's banner rules. Missing earlier records use the available count.
# Star Rail manual entries
Local manual records can add missing historical character/Light Cone results or correct visible pity. Choose game version, phase, date and time, item, rarity, draw count and featured result. Special three-phase and collaboration banners remain available where supported.
Manual entries and corrections remain separate from official records and are excluded from ordinary pull exports. Full application backups include them. Edit/delete only the selected local entry; official records are not rewritten.
# Data, cache and backups
Settings → Data & storage manages cache and backups. A custom location uses a PhainonLauncherCache subfolder. Migrate existing cache or rebuild it, then restart. Migration keeps the old files until you choose to remove them. Core records are not disposable cache.
Daily automatic backups have a configurable folder and retention count. Export all data creates a .phainonbackup file containing settings, paths, presets, shortcuts, themes, all pull accounts, Star Rail manual entries/corrections, playtime and owned custom artwork. Games, game screenshots, temporary credentials and rebuildable cache are excluded.
Import validates the manifest and file hashes and makes a recovery backup first. Merge records keeps current preferences; restore overwrites data contained in the backup. Keep local paths preserves this PC's game/cache/backup locations. Repeated merges deduplicate records and overlapping time in the same session. Import after ending game/plugin sessions; restart completes the restore.
# Theme, text and animation
Choose dark, light, system, custom color or wallpaper theme. Wallpaper colors follow the selected game; palette controls and transparency settings let you tune the background and pages. Choose built-in or cropped custom launcher icons. Imported backgrounds are stored as owned resources.
Chinese retains the original bundled font preference; other languages use suitable system fonts. Page duration is adjustable, including zero. Sidebar collapse keeps icon navigation. Settings remain one scrollable page with jump links and search.
# Shortcuts and minimal mode
With launcher focus, A/D changes games, Enter starts the selected game and W/S changes pages. Disable or remap them in Settings. Editing fields does not trigger game shortcuts.
Minimal mode loads Home, plugins and essential settings; tracking remains independent. Restart now applies immediately, Restart later saves for next launch, and Cancel restores the prior setting. Other feature pages stay unloaded.
# Release notes and toolbox
Version & help shows release notes, documentation and setup. New-version notices respect your saved preference. Toolbox features remain disabled pending adaptation; saved configurations are retained.
''',
'ja-JP': '''# 動作環境と言語
2.2は、システムにインストールされた.NET 10 x64とWindows App SDK 2.2 Runtimeを使用します。原神・スターレイルの従来プラグインには.NET 8 x64も必要です。これらのランタイムの重複同梱を廃止し、プラグインとTouchUI本体は保持します。
メイン画面の動作環境が不足していても、軽量な確認画面を開けます。「公式ダウンロード」から対応するx64版をインストールし、「再確認」を押してください。追加プラグイン用の不足だけであれば、基本機能は利用できます。
ガイドまたは「設定→言語と動作環境」で簡体字中国語、英語、日本語、韓国語、システムに合わせるを選べます。保存した言語は再起動後に全画面へ適用されます。記録内容は書き換えません。
# 初期設定ガイド
動作環境、ゲームとパス、基本設定、外観、ショートカット練習の5ステップです。既存設定は自動入力され、未インストールのゲームはパスを空欄にできます。任意の設定や練習はスキップできます。
基本設定には自動起動、計測、シンプルモード、ゲーム起動後のウィンドウ動作と終了後の復元があります。プレビューのアイコンサイズと間隔はホームと共通です。練習で実際のゲームは起動しません。「バージョンとヘルプ」からやり直せます。
# インストールとアンインストール
対象はWindows 10 2004（19041）以降とWindows 11のx64です。インストーラーはWinUI画面の前に動作環境を確認します。ドライブ直下を選ぶとPhainonLauncherフォルダーを追加します。デスクトップ、スタートメニュー、自動起動、トレイの設定を選べます。
更新では個人データを保持し、旧版の管理対象にある不要ファイルを削除します。実行中のランチャーを終了する前に確認します。インストーラー、設定、Windowsのアプリ一覧からアンインストールできます。個人データは既定で保持され、ゲーム本体とスクリーンショットは削除しません。
# ゲームとパス
「設定→パス設定」でYuanShen.exe／GenshinImpact.exe、StarRail.exe、ZenlessZoneZero.exe、PetitPlanet.exeを指定します。ホームでゲームを選び起動します。バージョンはローカルのゲーム情報から取得します。
起動ボタン横のメニューからゲーム設定、起動ページへのショートカット、スクリーンショットを開けます。FPS、解像度、モバイルUIのクイック設定はプラグイン設定と共通で、起動時の変更は次回に適用されます。
# Petit PlanetのFPS
ゲーム設定でPetitPlanet.exeを指定します。FPS制限解除は既定で無効です。1～1000を指定でき、1000は実質的な制限解除として扱われますが、実際のFPSは機器と負荷によって変わります。
継続維持は毎秒目標値を適用し、ゲーム終了時に終了します。無効時は一度適用して終了します。ホームから起動すると必要に応じて管理者権限を確認します。許可のキャンセルや失敗でゲームは終了しません。開発機では実ゲーム内の効果は未検証です。
# すべてのゲームとレイアウト
ホームのアイコン列から「すべてのゲーム」を開きます。「ホームに表示」は対応ページにも反映され、非表示でも記録とバックグラウンド計測を保持します。バージョン、場所、最終起動、容量とフォルダーを開く機能があります。容量計算は中断可能で、ディレクトリリンクをたどりません。
ホーム設定では起動エリアの左右、アイコンサイズと間隔を調整できます。既定値は右側、40、10です。長いプレイ時間はボタンを広げて表示します。ゲームアイコンをダブルクリックすると対応設定を開きます。
# 実行状態とウィンドウ
起動中・実行中は起動ボタンを無効化し、文字とアイコンを変更します。別の起動方法もパスとプロセスで識別します。終了後にボタンを戻します。実行検出は計測の有効・無効と独立しています。
「設定→起動とトレイ→ゲーム起動後」で維持、タスクバーへ最小化、トレイに格納を選べます。ランチャーと計測は継続します。終了後の復元はこの設定で自動的に格納した場合だけです。ガイドでも選べます。通常の最小化ボタンはタスクバーに最小化します。
ホームのプレイ時間ボタン内の緑点は現在計測中であることを示し、計測停止時に消えます。
# プレイ時間
各ゲームの合計、プレイ記録、日平均とグラフを個別に表示します。日・週・月の範囲を選べます。1日の開始時刻は時・分で指定でき、0時と4時のプリセットがあります。スリープを除き、計測停止中の時間は後から加算しません。
ホームの時間表示はゲームごとに選べます。「直近のプレイ」で記録ダイアログを開きます。シンプルモードでも統計ページを読み込まず計測できます。
# スクリーンショット
ホームのメニューからアルバムを開きます。日付ごとに新しい順で表示し、画像を選んで拡大できます。左右キーで移動し、戻ると元のスクロール位置を復元します。保存先を開く機能とシステムのアプリで開く機能があります。シンプルモードではアルバムを読み込みません。
# プラグインとモバイルUI
対象ゲームの共通スイッチを有効にします。依存関係や排他条件により変更できない項目があります。FPSは1～720または無制限です。即時適用の項目は保存時に送信し、その他は次回起動時に反映します。
原神とスターレイルのモバイルUIは独立した任意のコンポーネントです。有効にしてホームから起動します。無効時は動作しません。失敗時はそのゲームのスイッチを停止し、理由を保存します。再有効化時に確認します。
解像度プリセットは次回のモバイル起動だけに適用し、デスクトップ設定は保持します。名前、幅、高さを保存し、キャンセルで編集を破棄できます。「並び順を編集」でセクションと項目を移動でき、各ゲームと共通設定で記憶します。
# ガチャ分析
原神またはスターレイルとUIDを選択します。ゲーム内の公式履歴を開き、数ページ表示してから同期してください。スターレイルは完全に終了してキャッシュを保存します。両ゲームとも公式履歴リンクから同期できます。リンクには一時認証情報があるため共有しないでください。
原神のUIGF 2.x～4.x、スターレイルのUIGF 4.xと旧SRGFをインポートできます。アカウントと記録IDで重複を除いて統合します。通常のUIDエクスポートは公式記録のみです。同期失敗時に既存データは削除しません。サーバーに残っていない過去記録は取得できません。
日付、ガチャ、レアリティ、種類で絞り込みできます。種類別ではガチャを分けて表示し、折れ線、棒、カードを選べます。記録一覧はページ分割しません。折れ線は回数と★4・★5数を別軸で表示し、ホバーで月を確認、クリックで固定、ダブルクリックで解除します。金と紫はレアリティ、NEWは保存記録内での初入手です。
★5までの回数は同種の全保存記録を使い、月をまたいで計算します。未獲得の進行状況は「？」で表示します。限定・恒常とすり抜け率は各ガチャの規則に従い、前の記録がない場合は確認できる回数を使用します。
# スターレイルの手動記録
未保存のキャラクター・光円錐結果を追加し、表示可能なガチャの回数を補正できます。バージョン、期、日時、アイテム、レアリティ、回数、ピックアップ判定を指定します。対応する3期構成やコラボの選択を保持します。
手動追加と補正は公式記録と分離し、通常のガチャエクスポートには含めません。アプリ全体のバックアップには含めます。選択したローカル記録のみ編集・削除し、公式記録を書き換えません。
# データ、キャッシュ、バックアップ
「設定→データと保存先」で管理します。任意の保存先にはPhainonLauncherCacheを作成します。既存キャッシュを移行するか再生成し、再起動後に適用します。移行中は旧ファイルを保持し、重要な記録を一時キャッシュとして扱いません。
日次自動バックアップの保存先と保持数を指定できます。全データの.phainonbackupには設定、パス、プリセット、キー、テーマ、全UIDのガチャ、手動補正、プレイ時間、保存済み背景とアイコンを含みます。ゲーム本体、ゲームのスクリーンショット、一時認証情報、再生成可能なキャッシュは含めません。
インポートは一覧とハッシュを検証し、先に復旧用バックアップを作成します。統合は現在の設定を保持し、復元はバックアップ内のデータを上書きします。本機のパス保持を選べます。繰り返し統合しても同じ記録や同じセッションの重複時間を加算しません。ゲームとプラグインを終了してから実行し、再起動で完了します。
# テーマ、文字、アニメーション
ダーク、ライト、システム、カスタム色、壁紙連動を選べます。ゲームの背景に合わせた色、パレット、背景とページの透明度を調整できます。内蔵アイコンまたは切り抜いた独自画像を使用できます。
中国語の既定フォント設定を保持し、他言語は適切なシステムフォントを使用します。切り替え時間は0も指定できます。サイドバーを閉じてもアイコンで移動でき、設定は1つのスクロールページとジャンプ・検索で構成します。
# ショートカットとシンプルモード
ランチャーがアクティブなときA/Dでゲーム、Enterで起動、W/Sでページを切り替えます。設定で無効化・変更できます。入力欄の編集中にはゲーム用ショートカットを実行しません。
シンプルモードはホーム、プラグイン、必要設定のみを読み込み、計測は独立しています。今すぐ再起動で即時、後で再起動で次回に適用し、キャンセルで元に戻します。不要なページは読み込みません。
# 更新情報とツールボックス
バージョンとヘルプから更新情報、文書、初期設定を開けます。更新後の通知は保存済みの設定に従います。ツールボックスは対応待ちのため無効ですが、設定は保持します。
''',
'ko-KR': '''# 실행 환경 및 언어
2.2는 시스템에 설치된 호환 .NET 10 x64 런타임과 Windows App SDK 2.2 런타임을 사용합니다. 기존 원신·스타레일 플러그인에는 .NET 8 x64도 필요합니다. 런타임 중복 포함을 없앴으며 플러그인과 TouchUI 구성 요소는 유지됩니다.
주요 런타임이 없어도 가벼운 환경 확인 화면은 열립니다. 공식 다운로드에서 해당 x64 버전을 설치한 뒤 다시 확인을 누르세요. 선택적 플러그인 환경만 없으면 런처 기본 기능은 사용할 수 있습니다.
안내 화면 또는 설정 → 언어 및 실행 환경에서 중국어 간체, 영어, 일본어, 한국어, 시스템 설정 따르기를 선택합니다. 저장한 언어를 모든 화면에 적용하려면 다시 시작하세요. 기록 내용은 변경되지 않습니다.
# 초기 설정 안내
실행 환경, 게임 및 경로, 기본 설정, 모양, 단축키 연습의 다섯 단계입니다. 기존 설정이 자동 입력되며 설치하지 않은 게임의 경로는 비워 둘 수 있습니다. 선택적 설정과 연습은 건너뛸 수 있습니다.
기본 설정에는 자동 시작, 시간 기록, 간소화 모드, 게임 실행 후 창 동작과 종료 후 복원이 포함됩니다. 미리 보기는 홈과 동일한 아이콘 크기와 간격을 사용합니다. 단축키 연습으로 실제 게임이 실행되지는 않습니다. 버전 및 도움말에서 다시 열 수 있습니다.
# 설치 및 제거
지원 대상은 Windows 10 2004(19041) 이상과 Windows 11 x64입니다. WinUI 설치 화면을 열기 전에 실행 환경을 확인합니다. 드라이브 루트를 선택하면 PhainonLauncher 폴더를 추가합니다. 바탕 화면, 시작 메뉴, 자동 시작, 트레이 옵션을 선택할 수 있습니다.
업데이트는 개인 데이터를 보관하며 이전 설치가 관리하던 불필요한 파일을 제거합니다. 실행 중인 런처를 종료하기 전에 확인합니다. 설치 파일, 설정, Windows 앱 목록에서 제거할 수 있습니다. 개인 데이터는 기본적으로 보관하며 게임 파일과 스크린샷은 삭제하지 않습니다.
# 게임 및 경로
설정 → 경로 설정에서 YuanShen.exe/GenshinImpact.exe, StarRail.exe, ZenlessZoneZero.exe, PetitPlanet.exe를 지정합니다. 홈에서 게임을 선택해 시작하세요. 게임 버전은 로컬 게임 정보에서 읽습니다.
시작 버튼 옆 메뉴에서 게임 설정, 실행 페이지 바로 가기, 스크린샷을 열 수 있습니다. 빠른 FPS, 해상도, 모바일 UI 설정은 플러그인 설정과 공유하며 실행 관련 변경은 다음 실행 시 적용됩니다.
# Petit Planet FPS
게임 설정에서 PetitPlanet.exe를 지정합니다. FPS 제한 해제는 기본적으로 꺼져 있습니다. 목표 값은 1~1000이며 1000은 사실상 제한 없는 값입니다. 실제 FPS는 하드웨어와 부하에 따라 달라집니다.
계속 유지 모드는 매초 목표 값을 적용하고 게임 종료 시 함께 종료합니다. 끄면 한 번 적용한 후 종료합니다. 홈에서 시작하면 필요 시 관리자 권한을 요청합니다. 권한 취소나 도구 실패로 게임을 종료하지 않습니다. 개발 환경에서는 실제 게임 내 효과를 테스트하지 않았습니다.
# 모든 게임 및 레이아웃
홈 아이콘 줄에서 모든 게임을 엽니다. 홈에 표시 설정은 지원 페이지에도 반영되며 숨긴 게임의 데이터와 백그라운드 기록은 유지됩니다. 버전, 위치, 마지막 실행, 크기와 폴더 열기를 제공합니다. 크기 계산은 중단할 수 있으며 폴더 링크를 따라가지 않습니다.
홈 설정에서 실행 영역의 좌우 위치, 아이콘 크기와 간격을 조절합니다. 기본값은 오른쪽, 크기 40, 간격 10입니다. 긴 플레이 시간은 버튼을 넓혀 표시합니다. 게임 아이콘을 두 번 클릭하면 해당 플러그인 또는 게임 설정을 엽니다.
# 실행 상태 및 창 동작
게임 시작 중 또는 실행 중에는 시작 버튼을 비활성화하고 문구와 아이콘을 변경합니다. 외부에서 시작한 게임도 경로와 프로세스로 확인합니다. 종료 후 버튼이 복원됩니다. 실행 감지는 시간 기록 여부와 별개입니다.
설정 → 시작 및 트레이 → 게임 실행 후에서 창 유지, 작업 표시줄로 최소화, 트레이로 숨기기를 선택할 수 있습니다. 런처와 시간 기록은 계속 실행됩니다. 게임 종료 후 복원은 이 설정으로 자동으로 숨기거나 최소화한 창에만 적용됩니다. 안내 화면에서도 설정할 수 있습니다. 일반 최소화 버튼은 계속 작업 표시줄로 최소화합니다.
홈 플레이 시간 버튼 안의 초록 점은 현재 시간을 기록 중임을 뜻하며 기록이 중지되면 사라집니다.
# 플레이 시간
게임별 총 시간, 세션, 일평균과 그래프를 제공합니다. 최근 일·주·월 범위를 선택합니다. 일일 시작 시각은 시·분으로 지정하며 0시와 4시 프리셋이 있습니다. 절전 시간을 제외하고 기록을 끈 기간을 나중에 추가하지 않습니다.
홈 시간 표시 여부는 게임별로 지정합니다. 최근 세션을 누르면 기록 대화 상자를 엽니다. 간소화 모드에서도 통계 페이지를 불러오지 않고 시간을 기록할 수 있습니다.
# 스크린샷
홈 메뉴에서 앨범을 엽니다. 날짜별 최신순으로 표시하며 이미지를 선택해 확대합니다. 좌우 키로 이동하고 돌아오면 이전 스크롤 위치를 복원합니다. 스크린샷 폴더와 시스템 앱으로 열기를 제공합니다. 간소화 모드에서는 앨범을 불러오지 않습니다.
# 플러그인 및 모바일 UI
게임의 통합 플러그인 스위치를 켜세요. 의존 관계나 충돌 조건에 따라 일부 항목을 변경할 수 없습니다. FPS는 1~720 또는 무제한입니다. 즉시 적용 항목은 저장 시 전송하며 나머지는 다음 실행 시 적용됩니다.
원신과 스타레일 모바일 UI는 별도의 선택적 구성 요소입니다. 켠 후 홈에서 시작하세요. 끄면 실행되지 않습니다. 실패 시 해당 게임의 스위치를 끄고 이유를 저장하며 다시 켤 때 확인합니다.
해상도 프리셋은 다음 모바일 실행에만 적용하고 데스크톱 설정은 유지합니다. 이름, 너비, 높이를 저장하며 취소하면 편집을 버립니다. 순서 편집에서 그룹과 항목을 이동할 수 있고 각 게임 및 일반 설정의 순서를 따로 기억합니다.
# 뽑기 분석
원신 또는 붕괴: 스타레일과 계정 UID를 선택합니다. 게임 내 공식 기록을 열고 몇 페이지를 넘긴 뒤 동기화하세요. 스타레일은 캐시 저장을 위해 게임을 완전히 종료합니다. 두 게임 모두 공식 기록 링크로 동기화할 수 있습니다. 링크에는 임시 인증 정보가 있으므로 공유하지 마세요.
원신 UIGF 2.x~4.x, 스타레일 UIGF 4.x 및 이전 SRGF를 가져올 수 있습니다. 계정과 기록 ID를 기준으로 중복 없이 병합합니다. 일반 UID 내보내기에는 공식 기록만 포함됩니다. 동기화 실패 시 기존 데이터는 보관하며 서버에 남아 있지 않은 과거 기록은 가져올 수 없습니다.
날짜, 배너, 등급, 종류별로 필터링합니다. 배너 분리 보기와 꺾은선, 막대, 카드를 제공하며 기록 목록은 페이지로 나누지 않습니다. 꺾은선은 뽑기 수와 4·5성 수량을 다른 축으로 표시합니다. 마우스를 올려 월별 확인, 클릭으로 고정, 두 번 클릭으로 해제합니다. 금색·보라색은 등급이며 NEW는 저장된 기록 안에서 최초 획득을 뜻합니다.
5성 간격은 같은 배너 종류의 전체 저장 기록을 기준으로 월을 넘어 계산합니다. 진행 중인 천장은 물음표로 표시합니다. 한정·상시 구분과 반천장 픽업 획득률은 배너 규칙에 따르며 이전 기록이 없으면 확인 가능한 수부터 계산합니다.
# 스타레일 수동 기록
저장되지 않은 캐릭터·광추 획득을 추가하거나 보이는 배너의 뽑기 수를 보정합니다. 버전, 차수, 날짜와 시간, 아이템, 등급, 뽑기 수, 픽업 여부를 지정합니다. 지원되는 3차 구성 및 콜라보 배너를 선택할 수 있습니다.
수동 기록과 보정은 공식 기록과 별도로 보관하며 일반 뽑기 내보내기에는 포함하지 않습니다. 전체 앱 백업에는 포함됩니다. 선택한 로컬 기록만 편집·삭제하고 공식 기록을 수정하지 않습니다.
# 데이터, 캐시 및 백업
설정 → 데이터 및 저장소에서 관리합니다. 사용자 지정 위치 아래에 PhainonLauncherCache 폴더를 만듭니다. 기존 캐시를 옮기거나 다시 생성하고 다시 시작하면 적용됩니다. 마이그레이션 중 이전 파일은 유지하며 중요한 기록은 임시 캐시로 처리하지 않습니다.
일일 자동 백업의 폴더와 보관 개수를 지정할 수 있습니다. 전체 .phainonbackup에는 설정, 경로, 프리셋, 단축키, 테마, 모든 UID의 뽑기, 수동 보정, 플레이 시간, 저장된 배경과 아이콘을 포함합니다. 게임 파일, 게임 스크린샷, 임시 인증 정보와 재생성 가능한 캐시는 제외됩니다.
가져오기는 파일 목록과 해시를 검사하고 먼저 복구용 백업을 만듭니다. 병합은 현재 설정을 보관하며 복원은 백업에 포함된 데이터를 덮어씁니다. 이 PC의 경로 보관을 선택할 수 있습니다. 반복 병합해도 같은 기록과 같은 세션의 겹치는 시간을 중복 계산하지 않습니다. 게임과 플러그인을 종료한 뒤 실행하고 다시 시작하면 완료됩니다.
# 테마, 글꼴 및 애니메이션
다크, 라이트, 시스템, 사용자 지정 색상, 배경에 맞춤을 선택할 수 있습니다. 게임 배경에 따른 색상, 색상표, 배경 및 페이지 투명도를 조절합니다. 내장 아이콘 또는 자른 사용자 지정 이미지를 사용합니다.
중국어 기본 글꼴 설정을 유지하며 다른 언어는 적절한 시스템 글꼴을 사용합니다. 전환 시간은 0으로도 설정할 수 있습니다. 사이드바를 접어도 아이콘으로 이동할 수 있으며 설정은 바로 이동 링크와 검색이 있는 하나의 스크롤 페이지입니다.
# 단축키 및 간소화 모드
런처에 포커스가 있을 때 A/D로 게임, Enter로 실행, W/S로 페이지를 전환합니다. 설정에서 끄거나 변경할 수 있습니다. 입력란을 편집할 때는 게임 단축키가 작동하지 않습니다.
간소화 모드는 홈, 플러그인, 필수 설정만 불러오며 시간 기록은 별개입니다. 지금 다시 시작하면 즉시 적용하고, 나중에 다시 시작하면 다음에 적용하며, 취소하면 이전 설정으로 돌아갑니다. 필요 없는 페이지는 불러오지 않습니다.
# 업데이트 공지 및 도구 상자
버전 및 도움말에서 공지, 문서, 초기 설정을 엽니다. 업데이트 후 알림은 저장한 설정을 따릅니다. 도구 상자는 호환 작업 대기 중으로 비활성화되어 있으나 설정은 보관됩니다.
'''
}
folder=root/'v2/Assets/Locales'; folder.mkdir(parents=True,exist_ok=True)
for language,content in docs.items(): (folder/('UsageGuide-'+{'en-US':'english','ja-JP':'japanese','ko-KR':'korean'}[language]+'.txt')).write_text(content,encoding='utf-8')
print('Updated Chinese guide/release notes and three localized guides.')
