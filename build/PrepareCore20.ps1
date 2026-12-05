$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$source=Join-Path $root 'src'
$core=Join-Path $root 'v2\Core'
$utf8=[Text.UTF8Encoding]::new($true)
if(!(Test-Path -LiteralPath (Join-Path $root 'release-1.5.1-text\PhainonLauncher.exe'))){& (Join-Path $PSScriptRoot 'InitializePublicAssets.ps1')}
foreach($name in @('LauncherState.cs','PlayTime.cs','WishArchive.cs','WishOdds.cs','WishSync.cs','RailWishCache.cs','TrayPreference.cs','RailWishPeriods.cs','PluginPreferences.cs','PluginOptionRules.cs','StartupRegistration.cs','IconAssets.cs')) {
    $text=[IO.File]::ReadAllText((Join-Path $source $name))
    if($name -eq 'LauncherState.cs') {
        # The native UI has a catalog of games; the original plugin backend remains a two-game component.
        $catalogStart=$text.IndexOf('    internal sealed class Game')
        $stateStart=$text.IndexOf('    internal sealed partial class LauncherState')
        $text=$text.Substring(0,$catalogStart)+$text.Substring($stateStart)
        $text=$text.Replace('return Flag(settings, "StarRailSelected") ? Game.Rail : Game.Genshin;', 'return ReadSelectedGame();')
        $text=$text.Replace('ReadLayoutNumber("GameIconSize", 45,', 'ReadLayoutNumber("GameIconSize", DefaultGameIconSize,')
        $text=$text.Replace('ReadLayoutNumber("GameIconSpacing", 15,', 'ReadLayoutNumber("GameIconSpacing", DefaultGameIconSpacing,')
        $text=$text.Replace('ChangeSettings(new Dictionary<string, object> { { "StarRailSelected", game.IsRail } });', 'SelectCatalogGame(game);')
        $text=$text.Replace('return Flag(settings, game.PathKey + "UsePlugin");', 'return game.SupportsPlugins && Flag(settings, game.PathKey + "UsePlugin");')
        $text=$text.Replace('ChangeSettings(new Dictionary<string, object> { { game.PathKey + "UsePlugin", value } });', 'if (value && !game.SupportsPlugins) throw new InvalidOperationException("该游戏尚未接入插件功能。");' + "`r`n            ChangeSettings(new Dictionary<string, object> { { game.PathKey + ""UsePlugin"", value } });")
        $text=$text.Replace('return Path.Combine(Path.GetDirectoryName(settingsFile), entry.IsRail ?', 'if (!entry.SupportsWishes) throw new InvalidOperationException("该游戏尚未接入抽卡分析。");' + "`r`n            return Path.Combine(Path.GetDirectoryName(settingsFile), entry.IsRail ?")
        $text=$text.Replace('if (!PluginAvailable) throw', 'if (!game.SupportsPlugins) throw new InvalidOperationException("该游戏尚未接入插件功能。");' + "`r`n            if (!PluginAvailable) throw")
        $text=$text.Replace('foreach (Game target in Game.All)', 'foreach (Game target in Game.PluginGames)')
        $text=$text.Replace('return Path.Combine(Path.GetDirectoryName(RequirePath(target)), "ScreenShot");', 'return GameScreenshots.Resolve(RequirePath(target));')
        $text=$text.Replace('using System.Windows.Input;', 'using Key = Windows.System.VirtualKey;')
        foreach($digit in 0..9){$text=$text.Replace('Key.D'+$digit,'Key.Number'+$digit)}
        $text=$text.Replace('Key.NumPad','Key.NumberPad')
        $text=$text.Replace('Enum.TryParse(values[i] as string, out keys[i])','Enum.TryParse(LegacyShortcutName(values[i] as string), out keys[i])')
        $text=$text.Replace('keys.Select(key => key.ToString()).ToArray()','keys.Select(CompatibleShortcutName).ToArray()')
        $text=$text.Replace('Assembly.GetExecutingAssembly().Location, pluginDir','Environment.ProcessPath, pluginDir')
        $text=$text.Replace('string system = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet");', 'string system = PhainonBootstrap.RuntimeProbe22.DotnetRoot(8) ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet");')
    }
    if($name -eq 'PlayTime.cs') { $text=$text.Replace('internal sealed class PlayTime','internal sealed partial class PlayTime') }
    [IO.File]::WriteAllText((Join-Path $core $name),$text,$utf8)
}
$text=[IO.File]::ReadAllText((Join-Path $source 'TouchUi.cs'))
$text=$text.Substring(0,$text.IndexOf('    internal sealed partial class MainWindow')) + "}`r`n"
$text=$text.Replace('using System.Windows;','').Replace('using System.Windows.Controls;','')
$text=$text.Replace('return Flag(settings, game.PathKey + "TouchUi");', 'return game.SupportsPlugins && Flag(settings, game.PathKey + "TouchUi");')
$text=$text.Replace('if (enabled && (!TouchUiSupported || !TouchUiAvailable))', 'if (enabled && !game.SupportsPlugins) throw new InvalidOperationException("该游戏尚未接入移动端界面。");' + "`r`n            if (enabled && (!TouchUiSupported || !TouchUiAvailable))")
$text=$text.Replace('foreach (Game target in Game.All)', 'foreach (Game target in Game.PluginGames)')
[IO.File]::WriteAllText((Join-Path $core 'TouchUiState.cs'),$text,$utf8)
$text=[IO.File]::ReadAllText((Join-Path $source 'RailWishManual.cs'))
$text=$text.Substring(0,$text.IndexOf('    internal sealed partial class MainWindow')) + "}`r`n"
$text=$text.Replace('using System.Windows;','').Replace('using System.Windows.Controls;','')
[IO.File]::WriteAllText((Join-Path $core 'RailWishManual.cs'),$text,$utf8)
$text=[IO.File]::ReadAllText((Join-Path $source 'WishStatistics.cs')).Replace('using System.Windows.Media;','')
$start=$text.IndexOf('        public ImageSource Picture')
$end=$text.IndexOf('        internal static WishResult[] Analyze', $start)
$text=$text.Substring(0,$start) + '        public string Picture { get { return WishArtwork.Shared.Value.Image(artwork); } }' + "`r`n`r`n" + $text.Substring($end)
[IO.File]::WriteAllText((Join-Path $core 'WishStatistics.cs'),$text,$utf8)
$text=[IO.File]::ReadAllText((Join-Path $source 'WishArtwork.cs')).Replace('using System.Windows.Media;','').Replace('using System.Windows.Media.Imaging;','')
$text=$text.Replace('ImageSource','string')
$start=$text.IndexOf('            using (Stream stream = entry.Open())',$text.IndexOf('internal string Image'))
$text=$text.Substring(0,$start)+@'
            string folder = AppStorage.Cache("Artwork");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Path.GetFileName(item.image));
            if (!File.Exists(file))
            {
                string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try { using (var source = entry.Open()) using (var output = File.Create(temporary)) source.CopyTo(output);
                    File.Move(temporary, file, false); }
                catch (IOException) { if (!File.Exists(file)) throw; }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
            images[item.image] = file;
            return file;
        }
    }
}
'@
[IO.File]::WriteAllText((Join-Path $core 'WishArtwork.cs'),$text,$utf8)
Copy-Item -LiteralPath (Join-Path $source 'App.manifest') -Destination (Join-Path $root 'v2\app.manifest') -Force
# Extract existing embedded artwork without changing original assets.
if(Test-Path -LiteralPath (Join-Path $root 'release-1.5.1-text\PhainonLauncher.exe')) {
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $root 'release-1.5.1-text\PhainonLauncher.exe')))
$assets=Join-Path $root 'v2\Assets'
foreach($pair in @(@('Phainon.Icon1','logo.png'),@('Phainon.GenshinBackground','genshin.jpg'),@('Phainon.RailBackground','rail.jpg'),@('Phainon.GenshinIcon','genshin.ico'),@('Phainon.RailIcon','rail.ico'))) {
    $stream=$assembly.GetManifestResourceStream($pair[0]);$output=[IO.File]::Create((Join-Path $assets $pair[1]))
    try{$stream.CopyTo($output)}finally{$stream.Dispose();$output.Dispose()}
}
Add-Type -AssemblyName System.Drawing
foreach($number in 1..5) {
    $stream=$assembly.GetManifestResourceStream('Phainon.Icon'+$number)
    if($stream) {$output=[IO.File]::Create((Join-Path $assets ('icon-'+$number+'.png')));try{$stream.CopyTo($output)}finally{$stream.Dispose();$output.Dispose()}}
}
foreach($name in @('genshin','rail','launcher')) {
    if($name -eq 'launcher') {$icon=[Drawing.Icon]::ExtractAssociatedIcon((Join-Path $root 'release-1.5.1-text\PhainonLauncher.exe'));$f=[IO.File]::Create((Join-Path $assets 'launcher.ico'));try{$icon.Save($f)}finally{$f.Dispose();$icon.Dispose()};continue}
    $icon=[Drawing.Icon]::new((Join-Path $assets ($name+'.ico')),256,256);$bitmap=$icon.ToBitmap()
    try{$bitmap.Save((Join-Path $assets ($name+'.png')),[Drawing.Imaging.ImageFormat]::Png)}finally{$bitmap.Dispose();$icon.Dispose()}
}
Copy-Item -LiteralPath (Join-Path $root 'release-1.5.1-text\Assets\SDK_SC_Web.ttf') -Destination $assets -Force
# Build a full multi-resolution icon from the original transparent PNG.
$logo=[Drawing.Bitmap]::new((Join-Path $assets 'logo.png'))
$sizes=@(16,24,32,48,64,128,256)
$frames=@()
try {
    foreach($size in $sizes) { $bitmap=[Drawing.Bitmap]::new($logo,$size,$size);$memory=[IO.MemoryStream]::new();try{$bitmap.Save($memory,[Drawing.Imaging.ImageFormat]::Png);$frames+=,@($memory.ToArray())}finally{$bitmap.Dispose();$memory.Dispose()} }
    $writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $assets 'launcher.ico')))
    try { $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count);$offset=6+16*$sizes.Count
        for($i=0;$i -lt $sizes.Count;$i++) { $writer.Write([byte]($sizes[$i]%256));$writer.Write([byte]($sizes[$i]%256));$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([int]$frames[$i].Count);$writer.Write([int]$offset);$offset+=$frames[$i].Count }
        foreach($frame in $frames){$writer.Write([byte[]]$frame)}
    } finally {$writer.Dispose()}
} finally {$logo.Dispose()}
}
