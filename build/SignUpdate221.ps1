[CmdletBinding()]
param([Parameter(Mandatory)][string]$Installer,[Parameter(Mandatory)][string]$PrivateKey,[ValidateSet('stable','preview')][string]$Channel='preview',[string]$NotesFile,[string]$OutputDirectory)
$ErrorActionPreference='Stop'
$version221=(Get-Item -LiteralPath $Installer).VersionInfo.ProductVersion
if($version221 -notmatch '^\d+\.\d+\.\d+$'){throw 'A three-part release version is required.'}
$file221='PhainonLauncher-'+$version221+'-Setup.exe'
if((Split-Path -Leaf $Installer) -ne $file221){throw 'Installer filename must match its embedded version.'}
$output221=if($OutputDirectory){[IO.Path]::GetFullPath($OutputDirectory)}else{Join-Path (Split-Path -Parent ([IO.Path]::GetFullPath($Installer))) ('update-'+$version221)}
New-Item -ItemType Directory -Path $output221 -Force | Out-Null
$notes221=if($NotesFile){[IO.File]::ReadAllText([IO.Path]::GetFullPath($NotesFile))}else{'PhainonLauncher '+$version221}
$manifest221=[ordered]@{Product='PhainonLauncher';Version=$version221;Tag='v'+$version221;Channel=$Channel;File=$file221;Size=(Get-Item -LiteralPath $Installer).Length;SHA256=(Get-FileHash -LiteralPath $Installer).Hash;Notes=$notes221;WindowsBuild=19041;Architecture='x64';MinimumUpdater='2.2.1'}
$localized221=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ReleaseNotes22.tsv') | Where-Object { $_.StartsWith($version221+"`t") } | Select-Object -First 1
if($localized221){$columns221=$localized221.Split("`t");if($columns221.Count -eq 4){$manifest221.NotesByLanguage=@{'zh-CN'=$notes221;'en-US'=$columns221[1].Replace('\n',"`n");'ja-JP'=$columns221[2].Replace('\n',"`n");'ko-KR'=$columns221[3].Replace('\n',"`n")}}}
$raw221=[Text.Encoding]::UTF8.GetBytes(($manifest221 | ConvertTo-Json -Depth 4))
$rsa221=[Security.Cryptography.RSA]::Create()
try{
    $rsa221.ImportFromPem([IO.File]::ReadAllText([IO.Path]::GetFullPath($PrivateKey)))
    $source221=Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\v2\UpdateSource221.json') -Raw | ConvertFrom-Json
    $public221=[Security.Cryptography.RSA]::Create()
    try{$public221.ImportFromPem($source221.PublicKey);if([Convert]::ToHexString($public221.ExportSubjectPublicKeyInfo()) -ne [Convert]::ToHexString($rsa221.ExportSubjectPublicKeyInfo())){throw 'Signing key does not match the public key compiled into this project.'}}finally{$public221.Dispose()}
    $signature221=$rsa221.SignData($raw221,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
    [IO.File]::WriteAllBytes((Join-Path $output221 'update.json'),$raw221)
    [IO.File]::WriteAllText((Join-Path $output221 'update.sig'),[Convert]::ToBase64String($signature221),[Text.Encoding]::ASCII)
    ($manifest221.SHA256+'  '+$file221) | Set-Content -LiteralPath (Join-Path $output221 'SHA256SUMS.txt') -Encoding ascii
}finally{$rsa221.Dispose()}
Get-ChildItem -LiteralPath $output221 -File | Select-Object Name,Length
