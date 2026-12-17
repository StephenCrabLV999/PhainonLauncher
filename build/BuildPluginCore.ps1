[CmdletBinding()]
param([Parameter(Mandatory)][string]$Archive,[string]$Destination='LocalComponents/Plugin',[string]$ClockSource)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$destinationPath=[IO.Path]::GetFullPath($Destination)
$clock=if($ClockSource){[IO.Path]::GetFullPath($ClockSource)}else{Join-Path $destinationPath 'ulk_ysr_tools\genshin_advan_72_quickadjclock.dll'}
if(!(Test-Path -LiteralPath $clock)){throw 'Supply the existing clock component. The plugin archive does not replace it.'}
$clockBytes=[IO.File]::ReadAllBytes($clock)
$stage=Join-Path $PSScriptRoot ('qa-plugin/extract-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path "$stage/ulk_ysr_tools" -Force|Out-Null
$bundle=Join-Path $stage 'unlocker-ysr-s.exe'
$zip=[IO.Compression.ZipFile]::OpenRead([IO.Path]::GetFullPath($Archive))
try{$entry=$zip.GetEntry('unlocker-ysr-s.exe');if(!$entry){throw 'Plugin entry missing'};[IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$bundle)}finally{$zip.Dispose()}
& (Join-Path $PSScriptRoot 'ExtractPluginCore.ps1') -Bundle $bundle -Destination $stage
$runtime=Get-ChildItem "$env:ProgramFiles/dotnet/shared/Microsoft.NETCore.App" -Directory -Filter '8.0.*'|Sort-Object {[version]$_.Name} -Descending|Select-Object -First 1
if(!$runtime){throw '.NET 8 x64 runtime is required to build the existing plugin worker.'}
$refs=@('System.Private.CoreLib','System.Runtime','System.ObjectModel','System.Diagnostics.Process','System.ComponentModel.Primitives','System.Memory','System.Console','System.Threading','System.Threading.Thread','System.Text.Json')|ForEach-Object {"/reference:$($runtime.FullName)/$_.dll"}
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /noconfig /nostdlib+ /target:exe /platform:x64 /codepage:65001 "/out:$stage/PhainonPlugin.dll" @refs "/reference:$stage/unlockfps_cli.dll" (Join-Path $root 'src/worker/PluginWorker.cs')
if($LASTEXITCODE){throw 'Plugin adapter does not compile against the supplied version.'}
Copy-Item (Join-Path $root 'src/worker/PhainonPlugin.runtimeconfig.json') $stage
[IO.File]::WriteAllBytes((Join-Path $stage 'ulk_ysr_tools/genshin_advan_72_quickadjclock.dll'),$clockBytes)
New-Item -ItemType Directory -Path $destinationPath -Force|Out-Null
foreach($file in Get-ChildItem $stage -File -Recurse|Where-Object {$_.Name -ne 'unlocker-ysr-s.exe'}){
    $target=Join-Path $destinationPath $file.FullName.Substring($stage.Length+1)
    New-Item -ItemType Directory -Path (Split-Path $target) -Force|Out-Null;Copy-Item -LiteralPath $file.FullName -Destination $target -Force
}
Write-Output 'Plugin core and worker updated. Clock bytes preserved; TouchUI is not modified.'
