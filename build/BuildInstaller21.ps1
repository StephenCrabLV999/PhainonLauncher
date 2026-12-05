[CmdletBinding()]
param([Parameter(Mandatory)][string]$Release,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$version=(Get-Item -LiteralPath (Join-Path $Release 'PhainonLauncher.exe')).VersionInfo
$stage=Join-Path ([IO.Path]::GetTempPath()) ('PhainonSetupBuild21-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    $archive=Join-Path $stage 'payload.zip'
    $level=if([Enum]::GetNames([IO.Compression.CompressionLevel]) -contains 'SmallestSize'){[IO.Compression.CompressionLevel]::SmallestSize}else{[IO.Compression.CompressionLevel]::Optimal}
    [IO.Compression.ZipFile]::CreateFromDirectory($Release,$archive,$level,$false)
    $metadata=Join-Path $stage 'Version.cs'
    @"
[assembly: System.Reflection.AssemblyFileVersion("$($version.FileVersion)")]
[assembly: System.Reflection.AssemblyInformationalVersion("$($version.ProductVersion)")]
[assembly: System.Reflection.AssemblyProduct("PhainonLauncher")]
[assembly: System.Reflection.AssemblyTitle("PhainonLauncher Setup")]
"@ | Set-Content -LiteralPath $metadata -Encoding utf8
    $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $references=@('System.dll','System.Core.dll','System.Windows.Forms.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll') | ForEach-Object {'/reference:'+(Join-Path $framework $_)}
    $arguments=@('/nologo','/target:winexe','/platform:x64','/codepage:65001',"/out:$Output","/resource:$archive,Phainon.InstallPayload","/win32icon:$root\v2\Assets\launcher.ico","/win32manifest:$root\src\App.manifest")+$references+@((Join-Path $PSScriptRoot 'SetupBootstrap21.cs'),$metadata)
    & (Join-Path $framework 'csc.exe') @arguments
    if($LASTEXITCODE){throw 'Native setup bootstrap build failed.'}
    Get-Item -LiteralPath $Output | Select-Object FullName,Length
} finally { Get-ChildItem -LiteralPath $stage -File | Remove-Item; Remove-Item -LiteralPath $stage }
