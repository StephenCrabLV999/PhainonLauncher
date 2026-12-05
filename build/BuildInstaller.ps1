[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Release,
    [Parameter(Mandatory)][string]$Output
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $Release 'PhainonLauncher.exe'
$version = (Get-Item -LiteralPath $exe).VersionInfo
if (!$version.ProductVersion) { throw 'Build the launcher before building the installer.' }
if ([version]$version.ProductVersion -ge [version]'2.2') { & (Join-Path $PSScriptRoot 'BuildInstaller22.ps1') -Release $Release -Output $Output; return }
if ([version]$version.ProductVersion -ge [version]'2.1') { & (Join-Path $PSScriptRoot 'BuildInstaller21.ps1') -Release $Release -Output $Output; return }
if (!(Test-Path -LiteralPath (Join-Path $Release 'Plugin\PhainonPlugin.dll') -PathType Leaf)) {
    throw 'Installer input is missing the integrated plugin. Select the complete release directory.'
}
$requiredComponents = @('Runtime\dotnet.exe')
if ([version]$version.ProductVersion -ge [version]'2.0') {
    $requiredComponents += 'resources.pri', 'Microsoft.ui.xaml.dll', 'coreclr.dll', 'System.Private.CoreLib.dll', 'PhainonLauncher.dll'
}
if ([version]$version.ProductVersion -ge [version]'1.5') {
    $requiredComponents += 'TouchUI\TouchUILaunch.exe', 'TouchUI\TouchUILaunch.dll', 'Assets\SDK_SC_Web.ttf'
}
foreach ($component in $requiredComponents) {
    if (!(Test-Path -LiteralPath (Join-Path $Release $component) -PathType Leaf)) {
        throw "Installer input is missing $component. Select a complete release directory."
    }
}
$temp = Join-Path ([IO.Path]::GetTempPath()) ('PhainonSetup-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $temp
try {
    $archive = Join-Path $temp 'payload.zip'
    # Stronger Deflate remains compatible with the existing offline .NET Framework installer.
    $compression = [IO.Compression.CompressionLevel]::Optimal
    if ([Enum]::GetNames([IO.Compression.CompressionLevel]) -contains 'SmallestSize') {
        $compression = [IO.Compression.CompressionLevel]::SmallestSize
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($Release, $archive, $compression, $false)
    $metadata = Join-Path $temp 'Version.cs'
    @"
[assembly: System.Reflection.AssemblyFileVersion("$($version.FileVersion)")]
[assembly: System.Reflection.AssemblyInformationalVersion("$($version.ProductVersion)")]
[assembly: System.Reflection.AssemblyProduct("PhainonLauncher")]
[assembly: System.Reflection.AssemblyTitle("PhainonLauncher Setup")]
"@ | Set-Content -LiteralPath $metadata -Encoding UTF8
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $references = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll',
        'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'Microsoft.CSharp.dll') |
        ForEach-Object { '/reference:' + (Join-Path $framework $_) }
    Add-Type -AssemblyName System.Drawing
    $icon = [Drawing.Icon]::ExtractAssociatedIcon((Resolve-Path -LiteralPath $exe).Path)
    $iconPath = Join-Path $temp 'setup.ico'
    $file = [IO.File]::Create($iconPath)
    try { $icon.Save($file) } finally { $file.Dispose(); $icon.Dispose() }
    $brandPath = Join-Path $temp 'brand.png'
    if (Test-Path -LiteralPath (Join-Path $Release 'Assets\logo.png')) {
        Copy-Item -LiteralPath (Join-Path $Release 'Assets\logo.png') -Destination $brandPath
    } else {
        $launcherAssembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $exe).Path))
        $brand = $launcherAssembly.GetManifestResourceStream('Phainon.Icon1')
        $file = [IO.File]::Create($brandPath)
        try { $brand.CopyTo($file) } finally { $file.Dispose(); $brand.Dispose() }
    }
    $compilerArgs = @('/nologo', '/target:winexe', '/platform:x64', '/codepage:65001',
        "/out:$Output", "/resource:$archive,Phainon.InstallPayload", "/resource:$brandPath,Phainon.SetupBrand", "/win32icon:$iconPath",
        "/win32manifest:$root\src\App.manifest") + $references + @(
        (Join-Path $PSScriptRoot 'Setup.cs'), (Join-Path $PSScriptRoot 'SetupWizard.cs'),
        (Join-Path $root 'src\StartupRegistration.cs'), (Join-Path $root 'src\TrayPreference.cs'), $metadata)
    & (Join-Path $framework 'csc.exe') @compilerArgs
    if ($LASTEXITCODE -ne 0) { throw "Setup compilation exited with code $LASTEXITCODE." }
    Get-Item -LiteralPath $Output | Select-Object FullName,Length
}
finally {
    Get-ChildItem -LiteralPath $temp -File | Remove-Item
    Remove-Item -LiteralPath $temp
}
