# 1 Installation and requirements
This is a personal AI learning and hobby project. Do not use it for everyday or long-term gaming.
Use Windows 10 2004 (build 19041) or later, or Windows 11, on an x64 device. Run Setup, choose a folder and select shortcuts, Start menu registration and startup options. Selecting only a drive adds a PhainonLauncher subfolder automatically.
Setup has its own temporary runtime. If the client needs additional runtimes, Setup can download and install them, showing progress, or open the official downloads. Plugins also require .NET 8 x64. Recheck requirements in Settings → System and performance → Language and requirements.
To upgrade, use the existing installation folder and close the previous launcher when prompted. Personal data is retained. Open the launcher from the completion page if desired.

# 2 First-run setup
The guide covers visible games and executable paths, startup and timing preferences, theme/background/layout, and keyboard shortcuts. The tutorial can be skipped; preferences remain available in Settings.
For an installed game, select its game executable, not the official launcher's executable. Missing games can be downloaded later. Hiding a game also removes it from game selectors in plugins and analysis, while keeping its stored data.
Reopen the guide through Settings → About and help → Version and help.

# 3 Home and All games
Use the bottom icons to select a game. Home shows its local version, launch status and optional total playtime. A running game cannot be launched again. A green dot beside playtime indicates active tracking; click the playtime control to open statistics.
The menu beside Start game contains Game settings, Create desktop shortcut, Screenshots, and supported download/pre-download actions. A desktop shortcut opens that game's Home page in this launcher; it does not start the game immediately.
Game settings combines the path with supported quick plugin options. Its upper-right button opens full plugin settings. Double-clicking a supported game icon on Home also opens its plugins.
All games, at the bottom of Home, lists locations, versions, last launch times and disk usage. Open a game folder or change which games are visible there.

# 4 Game downloads and updates
An uninstalled game shows Download game. Choose a separate folder, channel, audio languages and bandwidth limit, then confirm resources and disk space. Locate an existing installation before downloading to avoid duplicates.
In full mode, installed games are checked in the background at startup. When an update is confirmed, Start game becomes Update game. Confirm it to begin; the button shows progress and returns to Start after verification. Close the game and its plugin session before installing updates.
Genshin, Honkai: Star Rail and Zenless Zone Zero support pre-download when the official resources are available. Pre-download prepares files without replacing the current version. The later update verifies and reuses those files, downloading missing or damaged parts.
Manage a task through its download or pre-download entry. Pause keeps files for resuming. Canceling pre-download stops the worker, then removes the files and partial downloads listed for that task. Older tasks may need an online resource-list rebuild; a failure is reported rather than deleting unrelated files.
Closing the task dialog or minimizing to tray keeps downloading. Exiting the launcher pauses safely. Do not let two launchers update the same folder simultaneously. A failed resource check does not mean the game must be reinstalled.

# 5 Plugins and mobile UI
Select Genshin or Honkai: Star Rail at the upper right of Plugins. Enable its master switch, edit supported options and click Save plugin settings. Common settings are separate. Dependent controls become unavailable when their prerequisite is off and may return to defaults.
Options marked for immediate application can update a supported running session, including FPS and background power saving. Clock speed, mobile UI and other restart-required options apply next launch; they are not forcibly hot-loaded.
Mobile UI uses the existing separate TouchUI component. Enable it, choose a resolution preset and start the game from Home. When off, that component is not run. Manage presets to add or edit dimensions; each game remembers its selection. Edit order changes plugin group and option order.
Genshin clock acceleration remains independent of the custom-DLL list switch. Petit Planet's FPS option is in Game settings. If a component fails, check the reported path, requirements and component files.

# 6 Wish analysis and records
Wish analysis supports Genshin and Honkai: Star Rail. Choose the game at the upper right and the UID at the upper left. Games and accounts keep separate records.
Open the game's wish/warp history and browse a few pages, then use Auto sync. For Star Rail, close the game first so its cache is written. The arrow beside Auto sync offers link sync, JSON import and current-UID export; Star Rail also offers local manual records. Do not share history links containing temporary authorization.
Imports merge records and remove duplicates. Star Rail manual records can fill missing history by version, banner phase and date/time, or correct the latest visible banner count. Manual entries stay local and are excluded from official-record exports.
Dates limit the analysis range. Filters opens pool, rarity and item-type options. The gray summary shows the current selection; Reset is at the dialog's upper right. Apply commits the draft, while Cancel preserves the current filters. Search by item name or ID at the top right.
Overview shows pull totals, five-star records and applicable non-guaranteed featured rates. Separate pools groups banner categories; All pools mixes them. Hover over the line chart for monthly details, click to lock a month, and double-click to unlock. The left axis is pulls; the right axis is four-/five-star counts.
Bars, cards and lists show portraits, rarity and draw counts. A question mark denotes pulls since the last five-star without another one yet. First acquisition, off-banner and luck labels are calculated only from stored history. Latest five-star shows the current account's newest five-star result.

# 7 Playtime and screenshots
Enable timing in setup or Settings and keep the launcher running, including in the tray. Tracking follows the configured game processes independently. Hiding the Home playtime control does not turn tracking off.
Playtime shows total and daily averages, streaks and longest sessions. Choose the daily reset hour/minute freely or use the midnight/04:00 presets. Click Latest session for session details.
Open Screenshots from the Home menu to browse images in time order and open their folder. If images are missing, verify the game path and its actual screenshot location.

# 8 Toolbox
Date calculator: choose a game, version and banner half to inspect the countdown and anniversaries. The timeline starts with three future versions and can expand. Dates follow stored rules and corrections; the official schedule takes precedence.
Pull savings: choose Genshin or Star Rail, the period and target banner; enter or import currency, limited tickets and optional paid currency. 160 currency equals one pull. Configure monthly passes, battle passes, top-ups/first-purchase bonuses and other income. Discount estimates are separate from base pulls.
Genshin new-UP, story, exploration and Miliastra rewards are managed only in Version reward plan. Set completion counts there. Adjust individual reward dates/amounts or exclude claimed entries in the ledger. Hover the pie chart for amounts and shares. Results are estimates, not guaranteed official rewards.
Redemption codes: choose game, region and a local account label, then refresh, filter, copy and mark codes used. Batch livestream copying writes separate entries into enabled Windows clipboard history; use Win+V to choose. Copying does not mark a code used or clear other history. Codes are region-specific and depend on source publication and expiry.

# 9 Settings categories
Settings remains one scrollable page. Its sidebar jumps to sections and search finds individual options. Expanding a category smoothly moves the following items.
Appearance covers dark/light/system/custom/background-following themes, background and module transparency, font, Home alignment, icons and spacing, backgrounds and animation duration. Restore Home defaults to icon size 40 and gap 10.
Games and launch covers paths, Windows startup, close/tray behavior, hiding the launcher after launch and showing it after game exit. Default shortcuts are A/D for games, Enter to start, W/S for sections; disable or rebind them as needed. Text entry controls suppress these shortcuts.
System and performance covers four interface languages, runtime checks and minimal mode. Minimal mode keeps Home, plugins and essential settings, with optional background timing. It uses system light/dark mode and does not initialize downloads or analysis/toolbox pages. Restart now applies immediately, Later applies next launch, and Cancel reverts the choice. Full mode restores previous preferences.
Most settings save immediately; plugin edits use Save. Top notifications expand in about one second, stay for five seconds and fade upward. Double-click to dismiss early. Confirmation dialogs still use their action buttons.

# 10 Data and backups
Settings → Data management → Data and storage manages cache location and data export/import/restore. Export a backup before moving data or restoring, and end games and plugin sessions first.
Backups cover launcher-managed preferences, wish and manual records, playtime, savings plans, code account labels and used marks. Game installations and screenshots must be backed up separately. Regenerable cache is different from personal records; clearing cache is not a backup.
Choose merge or replace as offered by the restore dialog. Verify game paths afterward, especially when moving between computers.

# 11 Launcher updates
Settings → Software updates includes manual checks, startup checks, automatic download/install, preview releases and announcement preferences. Major-only mode skips patches such as 2.4.5; turn it off to receive this release.
An available update can show a red dot on Settings and an announcement. Packages must pass signature, size and hash checks. Eligible adjacent versions can use a delta; otherwise a full package is used. Applying it exits and restarts the launcher.
Installation waits while a game or plugin is running. At exit, choose to install a ready update now or next launch. Successful installation confirmation retires the older installer and retains the current one for maintenance. Installed-version announcements can be disabled separately and re-enabled later.

# 12 Troubleshooting and uninstall
Launch failure: verify the game executable, runtimes and existing game/plugin sessions. Allow a previous session to finish cleanup before starting another. Read component errors instead of repeatedly pressing Start.
Wish sync failure: reopen in-game history and browse pages; for Star Rail, exit and retry. Use an existing valid history link or JSON backup if needed, keeping authorization links private.
Download failure: check network and free space, then resume/retry the same task. Pause retains data; pre-download cancellation cleans it. Do not delete the entire game folder after a failed check.
Minimize uses the taskbar. Close follows the exit/tray preference. Keep the launcher running in the background for tracking, downloads and session management.
Use Settings → About and help → Version and help → Uninstall launcher, or Windows Installed apps. Choose whether to retain data, and keep an independent backup if needed. Uninstalling the launcher does not uninstall games or shared system runtimes.
