[CmdletBinding()]
param([Parameter(Mandatory)][string]$Package,[Parameter(Mandatory)][string]$SignedUpdateDirectory,[Parameter(Mandatory)][string]$Output,[string]$SourceConfig)
$ErrorActionPreference='Stop'
$rootStandalone221=Split-Path -Parent $PSScriptRoot
$configStandalone221=if($SourceConfig){[IO.Path]::GetFullPath($SourceConfig)}else{Join-Path $rootStandalone221 'v2\UpdateSource221.json'}
$sourceStandalone221=Get-Content -LiteralPath $configStandalone221 -Raw | ConvertFrom-Json
$suffixStandalone221=if(Test-Path -LiteralPath (Join-Path $SignedUpdateDirectory 'update-v2.json')){'update-v2'}else{'update'}
$manifestStandalone221=Join-Path $SignedUpdateDirectory ($suffixStandalone221+'.json');$signatureStandalone221=Join-Path $SignedUpdateDirectory ($suffixStandalone221+'.sig')
$rsaStandalone221=[Security.Cryptography.RSA]::Create()
try{
    $rsaStandalone221.ImportFromPem($sourceStandalone221.PublicKey)
    if(!$rsaStandalone221.VerifyData([IO.File]::ReadAllBytes([IO.Path]::GetFullPath($manifestStandalone221)),[Convert]::FromBase64String([IO.File]::ReadAllText([IO.Path]::GetFullPath($signatureStandalone221))),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)){throw 'Invalid release signature.'}
    $xmlStandalone221=$rsaStandalone221.ToXmlString($false)
}finally{$rsaStandalone221.Dispose()}
$releaseStandalone221=Get-Content -LiteralPath $manifestStandalone221 -Raw | ConvertFrom-Json
$artifactStandalone221=@($releaseStandalone221.Deltas | Where-Object {$_.File -eq (Split-Path -Leaf $Package) -and $_.SHA256 -eq (Get-FileHash -LiteralPath $Package).Hash})
if($artifactStandalone221.Count -ne 1){throw 'Package does not match the signed release.'}
$outputStandalone221=[IO.Path]::GetFullPath($Output)
New-Item -ItemType Directory -Path (Split-Path -Parent $outputStandalone221) -Force | Out-Null
$metadataStandalone221=Join-Path (Split-Path -Parent $outputStandalone221) ('standalone-metadata-'+[Guid]::NewGuid().ToString('N')+'.cs')
@"
[assembly: System.Reflection.AssemblyInformationalVersion("$($releaseStandalone221.Version)")]
internal static class DeltaPublicKey221 { public const string Xml = @"$xmlStandalone221"; }
"@ | Set-Content -LiteralPath $metadataStandalone221 -Encoding utf8
try{
    $frameworkStandalone221=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $refsStandalone221=@('System.dll','System.Core.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll') | ForEach-Object {'/reference:'+(Join-Path $frameworkStandalone221 $_)}
    $argumentsStandalone221=@('/nologo','/target:winexe','/platform:x64','/codepage:65001',('/out:'+$outputStandalone221),('/resource:'+([IO.Path]::GetFullPath($Package))+',Phainon.Delta'),('/resource:'+([IO.Path]::GetFullPath($manifestStandalone221))+',Phainon.Release'),('/resource:'+([IO.Path]::GetFullPath($signatureStandalone221))+',Phainon.ReleaseSignature'))+$refsStandalone221+@((Join-Path $PSScriptRoot 'StandaloneDeltaBootstrap221.cs'),$metadataStandalone221)
    & (Join-Path $frameworkStandalone221 'csc.exe') @argumentsStandalone221
    if($LASTEXITCODE){throw 'Standalone delta bootstrap compilation failed.'}
}finally{Remove-Item -LiteralPath $metadataStandalone221 -ErrorAction SilentlyContinue}
Get-Item -LiteralPath $outputStandalone221 | Select-Object Name,Length
