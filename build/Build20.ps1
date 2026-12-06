[CmdletBinding()]
param([switch]$Installer,[switch]$Restore,[string]$ReleaseDirectory,[switch]$Preview,[switch]$ValidationSelfContained,[switch]$InstallerHost)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dotnet=Join-Path $PSScriptRoot 'tools\dotnet\dotnet.exe'
if(!(Test-Path -LiteralPath $dotnet)){ $dotnet=(Get-Command dotnet -ErrorAction Stop).Source }
$env:DOTNET_CLI_HOME=Join-Path $PSScriptRoot 'tools\dotnet-home'
$env:NUGET_PACKAGES=Join-Path $PSScriptRoot 'tools\packages'
& (Join-Path $PSScriptRoot 'PrepareCore20.ps1')
$project=Join-Path $root 'v2\PhainonLauncher.csproj'
$productVersion=([xml](Get-Content -LiteralPath $project -Raw)).SelectSingleNode('/Project/PropertyGroup/InformationalVersion').InnerText
$parsedVersion=[version]$productVersion
$fileVersion='{0}.{1}.{2}.{3}' -f $parsedVersion.Major,$parsedVersion.Minor,[Math]::Max(0,$parsedVersion.Build),[Math]::Max(0,$parsedVersion.Revision)
$deployment=@("-p:SelfContained=$($ValidationSelfContained.IsPresent.ToString().ToLowerInvariant())", "-p:WindowsAppSDKSelfContained=$($ValidationSelfContained.IsPresent.ToString().ToLowerInvariant())")
if($InstallerHost){$deployment+='-p:InstallerHost=true'}
if($Restore) { & $dotnet restore $project -p:Platform=x64 --ignore-failed-sources @deployment; if($LASTEXITCODE){throw 'Dependency restore failed.'} }
$release=if($ReleaseDirectory){[IO.Path]::GetFullPath($ReleaseDirectory)}else{Join-Path $root ('release-'+$productVersion)}
& $dotnet publish $project --no-restore -p:Platform=x64 -c Release -o $release -v:minimal @deployment
if($LASTEXITCODE){throw 'WinUI build/publish failed.'}
foreach($folder in $(if($InstallerHost){@()}else{@('Plugin','TouchUI')})) {
    $source=Join-Path $root ('release-1.5.1-text\'+$folder)
    if(!(Test-Path -LiteralPath $source)){$source=Join-Path $root ('LocalComponents\'+$folder)}
    if(!(Test-Path -LiteralPath $source)){Write-Warning "Optional component not supplied: $folder. See BUILDING.md.";continue}
    Copy-Item -LiteralPath $source -Destination $release -Recurse -Force
    foreach($file in Get-ChildItem -LiteralPath $source -File -Recurse) {
        $relative=$file.FullName.Substring($source.Length+1)
        if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath (Join-Path $release ($folder+'\'+$relative))).Hash){throw "Component copy mismatch: $folder\$relative"}
    }
}
Get-ChildItem -LiteralPath $release -Filter '*.pdb' -File | Remove-Item
if(!$ValidationSelfContained) {
    Move-Item -LiteralPath (Join-Path $release 'PhainonLauncher.exe') -Destination (Join-Path $release 'PhainonLauncher.App.exe') -Force
    $framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $metadata=Join-Path $release 'gate-version.cs'
    @"
[assembly: System.Reflection.AssemblyFileVersion("$fileVersion")]
[assembly: System.Reflection.AssemblyInformationalVersion("$productVersion")]
"@ | Set-Content -LiteralPath $metadata -Encoding utf8
    & (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:x64 /codepage:65001 "/out:$release\PhainonLauncher.exe" "/win32icon:$root\v2\Assets\launcher.ico" "/win32manifest:$root\v2\app.manifest" "/reference:$framework\System.dll" "/reference:$framework\System.Core.dll" "/reference:$framework\System.Drawing.dll" "/reference:$framework\System.Windows.Forms.dll" "/reference:$framework\System.Web.Extensions.dll" (Join-Path $PSScriptRoot 'RuntimeProbe22.cs') (Join-Path $PSScriptRoot 'RuntimeGate22.cs') $metadata
    if($LASTEXITCODE){throw 'Runtime gate build failed.'}; Remove-Item -LiteralPath $metadata
}
Get-Item -LiteralPath (Join-Path $release 'PhainonLauncher.exe') | Select-Object FullName,@{n='Version';e={$_.VersionInfo.ProductVersion}}
$uninstallFramework221=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$uninstallMetadata221=Join-Path $release 'uninstall-version.cs'
@"
[assembly: System.Reflection.AssemblyFileVersion("$fileVersion")]
[assembly: System.Reflection.AssemblyInformationalVersion("$productVersion")]
"@ | Set-Content -LiteralPath $uninstallMetadata221 -Encoding utf8
& (Join-Path $uninstallFramework221 'csc.exe') /nologo /target:winexe /platform:x64 /codepage:65001 "/out:$release\PhainonLauncher.Uninstall.exe" "/win32icon:$root\v2\Assets\launcher.ico" "/win32manifest:$root\v2\app.manifest" "/reference:$uninstallFramework221\System.dll" "/reference:$uninstallFramework221\System.Core.dll" "/reference:$uninstallFramework221\System.Windows.Forms.dll" (Join-Path $PSScriptRoot 'UninstallBootstrap221.cs') $uninstallMetadata221
if($LASTEXITCODE){throw 'Uninstaller bootstrap build failed.'}; Remove-Item -LiteralPath $uninstallMetadata221
if(!$InstallerHost) { & (Join-Path $PSScriptRoot 'BuildDownloadEngine24.ps1') -Destination (Join-Path $release 'DownloadEngine') -Restore:$Restore }
if($Installer) { $label=if($Preview){'-Preview'}else{''}; & (Join-Path $PSScriptRoot 'BuildInstaller.ps1') -Release $release -Output (Join-Path $root ('PhainonLauncher-'+$productVersion+$label+'-Setup.exe')) }
