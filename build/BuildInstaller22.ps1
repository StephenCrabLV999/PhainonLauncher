[CmdletBinding()]
param([Parameter(Mandatory)][string]$Release,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$release22=[IO.Path]::GetFullPath($Release)
$version22=(Get-Item -LiteralPath (Join-Path $release22 'PhainonLauncher.exe')).VersionInfo
foreach($required22 in @('PhainonLauncher.App.exe','PhainonLauncher.dll','Assets\RuntimePackages22.json','Plugin\PhainonPlugin.dll','TouchUI\TouchUILaunch.dll')) {if(!(Test-Path -LiteralPath (Join-Path $release22 $required22))){throw "Missing release component: $required22"}}
& (Join-Path $PSScriptRoot 'TestReleaseAssets244.ps1') -Release $release22
$stage22=Join-Path $PSScriptRoot ('qa-2.2-installer\package-'+[Guid]::NewGuid().ToString('N'))
$host22=Join-Path $stage22 'Host'
$payload22=Join-Path $stage22 'Payload'
New-Item -ItemType Directory -Path $stage22 | Out-Null
& (Join-Path $PSScriptRoot 'Build20.ps1') -ValidationSelfContained -InstallerHost -Restore -ReleaseDirectory $host22
if($LASTEXITCODE){throw 'Self-contained installer host build failed.'}
Copy-Item -LiteralPath $release22 -Destination $payload22 -Recurse
foreach($required22 in @('coreclr.dll','Microsoft.ui.xaml.dll','System.Private.CoreLib.dll','resources.pri','PhainonLauncher.exe')) {if(!(Test-Path -LiteralPath (Join-Path $host22 $required22))){throw "Missing installer runtime: $required22"}}
$archive22=Join-Path $PSScriptRoot ('qa-2.2-installer\payload-'+[Guid]::NewGuid().ToString('N')+'.zip')
$compression22=if([Enum]::GetNames([IO.Compression.CompressionLevel]) -contains 'SmallestSize'){[IO.Compression.CompressionLevel]::SmallestSize}else{[IO.Compression.CompressionLevel]::Optimal}
[IO.Compression.ZipFile]::CreateFromDirectory($stage22,$archive22,$compression22,$false)
$metadata22=Join-Path $stage22 'SetupVersion.cs'
@"
[assembly: System.Reflection.AssemblyFileVersion("$($version22.FileVersion)")]
[assembly: System.Reflection.AssemblyInformationalVersion("$($version22.ProductVersion)")]
[assembly: System.Reflection.AssemblyProduct("PhainonLauncher")]
[assembly: System.Reflection.AssemblyTitle("PhainonLauncher Setup")]
"@ | Set-Content -LiteralPath $metadata22 -Encoding utf8
$framework22=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$references22=@('System.dll','System.Core.dll','System.Windows.Forms.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll') | ForEach-Object {'/reference:'+(Join-Path $framework22 $_)}
$arguments22=@('/nologo','/target:winexe','/platform:x64','/codepage:65001',"/out:$Output","/resource:$archive22,Phainon.InstallPayload","/win32icon:$root\v2\Assets\launcher.ico","/win32manifest:$root\v2\app.manifest")+$references22+@((Join-Path $PSScriptRoot 'SetupBootstrap22.cs'),$metadata22)
& (Join-Path $framework22 'csc.exe') @arguments22
if($LASTEXITCODE){throw 'Setup compilation failed.'}
Get-Item -LiteralPath $Output | Select-Object FullName,Length
@{Host=$host22;Payload=$payload22;Archive=$archive22;Output=[IO.Path]::GetFullPath($Output)} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'qa-2.2-installer\package-result.json') -Encoding utf8
