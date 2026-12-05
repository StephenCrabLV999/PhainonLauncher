[CmdletBinding()]
param([Parameter(Mandatory)][string]$Installer,[Parameter(Mandatory)][string]$PrivateKey,[ValidateSet('stable','preview')][string]$Channel='preview',[string]$NotesFile,[string]$OutputDirectory,[string[]]$DeltaMetadata,[string]$PreviousFinalVersion)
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
if($DeltaMetadata){
    $targetDelta221=[version]$version221
    if(!$PreviousFinalVersion -or $targetDelta221.Build -ne 0 -or $DeltaMetadata.Count -gt 2){throw 'Delta releases require a next major target, previous final patch and at most two packages.'}
    $lastDelta221=[version]$PreviousFinalVersion
    $artifactsDelta221=@()
    foreach($metadataDelta221 in $DeltaMetadata){
        $itemDelta221=Get-Content -LiteralPath $metadataDelta221 -Raw | ConvertFrom-Json
        $baseDelta221=[version]$itemDelta221.BaseVersion
        $nextDelta221=($targetDelta221.Major -eq $baseDelta221.Major -and $targetDelta221.Minor -eq $baseDelta221.Minor+1) -or ($targetDelta221.Major -eq $baseDelta221.Major+1 -and $targetDelta221.Minor -eq 0)
        $isBaseDelta221=([Math]::Max(0,$baseDelta221.Build) -eq 0 -and [Math]::Max(0,$baseDelta221.Revision) -eq 0) -or $baseDelta221 -eq $lastDelta221
        if(!$nextDelta221 -or !$isBaseDelta221 -or [Math]::Max(0,$baseDelta221.Revision) -ne 0 -or [Math]::Max(0,$lastDelta221.Revision) -ne 0 -or $lastDelta221.Major -ne $baseDelta221.Major -or $lastDelta221.Minor -ne $baseDelta221.Minor){throw 'Only the prior major and its final patch may receive a delta.'}
        $fileDelta221=Join-Path (Split-Path -Parent ([IO.Path]::GetFullPath($metadataDelta221))) $itemDelta221.File
        if($itemDelta221.File -ne ('PhainonLauncher-'+$itemDelta221.BaseVersion+'-to-'+$version221+'-Delta.zip') -or !(Test-Path -LiteralPath $fileDelta221) -or $itemDelta221.Size -ne (Get-Item -LiteralPath $fileDelta221).Length -or $itemDelta221.Size -ge $manifest221.Size -or $itemDelta221.SHA256 -ne (Get-FileHash -LiteralPath $fileDelta221).Hash){throw 'Delta artifact metadata does not match its file.'}
        $artifactsDelta221+=$itemDelta221
    }
    if(@($artifactsDelta221 | Group-Object {$groupVersionDelta221=[version]$_.BaseVersion;'{0}.{1}.{2}.{3}' -f $groupVersionDelta221.Major,$groupVersionDelta221.Minor,[Math]::Max(0,$groupVersionDelta221.Build),[Math]::Max(0,$groupVersionDelta221.Revision)} | Where-Object Count -gt 1).Count){throw 'Duplicate delta base versions.'}
    $manifest221.PreviousFinalVersion=$PreviousFinalVersion;$manifest221.Deltas=$artifactsDelta221
}
$raw221=[Text.Encoding]::UTF8.GetBytes(($manifest221 | ConvertTo-Json -Depth 6))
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
