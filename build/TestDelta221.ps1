[CmdletBinding()]
param([string]$Application='D:\PhainonLauncher\build\qa-2.2.21\app\PhainonLauncher.exe',[string]$QaDirectory='D:\PhainonLauncher\build\qa-2.2.21\delta-tests')
$ErrorActionPreference='Stop'
$qaDelta221=[IO.Path]::GetFullPath($QaDirectory)
New-Item -ItemType Directory -Path $qaDelta221 -Force | Out-Null
$fixturesDelta221=Join-Path $qaDelta221 'fixtures';New-Item -ItemType Directory -Path $fixturesDelta221 -Force | Out-Null
foreach($pairDelta221 in @(@('base-major','2.2.0'),@('base-final','2.2.21'),@('base-middle','2.2.2'),@('target','2.3.0'),@('patch-one','2.3.1'),@('patch-two','2.3.2'))){
    $folderDelta221=Join-Path $fixturesDelta221 $pairDelta221[0];New-Item -ItemType Directory -Path $folderDelta221 -Force | Out-Null
    $codeDelta221=Join-Path $qaDelta221 ('fixture-'+$pairDelta221[0]+'.cs')
    @"
[assembly: System.Reflection.AssemblyFileVersion("$($pairDelta221[1]).0")]
[assembly: System.Reflection.AssemblyInformationalVersion("$($pairDelta221[1])")]
internal static class Fixture { static void Main() {} }
"@ | Set-Content -LiteralPath $codeDelta221 -Encoding utf8
    & (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe') /nologo /target:winexe /platform:x64 ('/out:'+(Join-Path $folderDelta221 'PhainonLauncher.exe')) $codeDelta221
    if($LASTEXITCODE){throw 'Fixture compilation failed.'}
    foreach($nameDelta221 in @('PhainonLauncher.App.exe','PhainonLauncher.Uninstall.exe')){Copy-Item -LiteralPath (Join-Path $folderDelta221 'PhainonLauncher.exe') -Destination (Join-Path $folderDelta221 $nameDelta221) -Force}
    'test resource index' | Set-Content -LiteralPath (Join-Path $folderDelta221 'resources.pri') -Encoding utf8
    ('version-specific test bytes '+$pairDelta221[1]) | Set-Content -LiteralPath (Join-Path $folderDelta221 'PhainonLauncher.dll') -Encoding utf8
    'unchanged file' | Set-Content -LiteralPath (Join-Path $folderDelta221 'unchanged.txt') -Encoding utf8
    if($pairDelta221[0] -eq 'target'){'new file' | Set-Content -LiteralPath (Join-Path $folderDelta221 'added.txt') -Encoding utf8}else{'obsolete file' | Set-Content -LiteralPath (Join-Path $folderDelta221 'obsolete.txt') -Encoding utf8}
}
$runDelta221=Start-Process -FilePath $Application -ArgumentList '--validate-delta-221',('"'+$qaDelta221+'"') -Wait -PassThru -WindowStyle Hidden
Get-Content -LiteralPath (Join-Path $qaDelta221 'delta-validation.txt')
if($runDelta221.ExitCode){throw 'Delta validation failed.'}
