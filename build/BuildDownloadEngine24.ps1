[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination,[switch]$Restore)
$ErrorActionPreference='Stop'
$root24=Split-Path -Parent $PSScriptRoot
$dotnet24=Join-Path $PSScriptRoot 'tools\dotnet\dotnet.exe'
if(!(Test-Path $dotnet24)){$dotnet24=(Get-Command dotnet -ErrorAction Stop).Source}
$env:DOTNET_CLI_HOME=Join-Path $PSScriptRoot 'tools\dotnet-home'
$env:NUGET_PACKAGES=Join-Path $PSScriptRoot 'tools\packages'
$native24=Join-Path $PSScriptRoot 'upstream-2.4\hpatch-native\windows64\hpatchz.exe'
$expected24='9703C694B5955C576D9F0E26E98B60941F0BBB53B382B1F1988D75D461E580CB'
if(!(Test-Path -LiteralPath $native24)){
    $zip24=Join-Path $PSScriptRoot 'upstream-2.4\hdiffpatch_v5.1.3_bin_windows64.zip'
    New-Item -ItemType Directory -Path (Split-Path -Parent $zip24) -Force | Out-Null
    Invoke-WebRequest 'https://github.com/sisong/HDiffPatch/releases/download/v5.1.3/hdiffpatch_v5.1.3_bin_windows64.zip' -OutFile $zip24
    if((Get-FileHash $zip24).Hash -ne '77F141386E5D8F785C1C846E10FBBC19B6C05AA00E3F59CC44670FB3F0E2AE94'){throw 'Native patch archive checksum mismatch.'}
    Expand-Archive $zip24 (Join-Path $PSScriptRoot 'upstream-2.4\hpatch-native') -Force
}
if((Get-FileHash $native24).Hash -ne $expected24){throw 'Native patch component checksum mismatch.'}
$project24=Join-Path $root24 'download-worker\Phainon.DownloadWorker.csproj'
if($Restore){& $dotnet24 restore $project24 -r win-x64 -v minimal;if($LASTEXITCODE){throw 'Download engine restore failed.'}}
& $dotnet24 publish $project24 --no-restore -c Release -o $Destination -v minimal
if($LASTEXITCODE){throw 'Download engine build failed.'}
Copy-Item $native24 (Join-Path $Destination 'hpatchz.exe') -Force
Copy-Item (Join-Path $root24 'vendor\Starward\LICENSE') (Join-Path $Destination 'Starward-LICENSE.txt') -Force
Copy-Item (Join-Path $root24 'download-worker\HDiffPatch-LICENSE.txt') $Destination -Force
Copy-Item (Join-Path $env:NUGET_PACKAGES 'starward.sharpsevenzip\2.0.130\LICENSE') (Join-Path $Destination 'SharpSevenZip-LICENSE.txt') -Force
Copy-Item (Join-Path $root24 'download-worker\THIRD-PARTY-NOTICES.md') $Destination -Force
Get-ChildItem $Destination -File -Filter '*.pdb' | Remove-Item
