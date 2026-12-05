[CmdletBinding()]
param([Parameter(Mandatory)][string]$Repository,[Parameter(Mandatory)][string]$SourceDirectory,[Parameter(Mandatory)][string]$Installer,[Parameter(Mandatory)][string]$SignedUpdateDirectory,[ValidateSet('stable','preview')][string]$Channel='preview',[switch]$Publish,[string]$DeltaDirectory,[string]$StandaloneDeltaDirectory)
$ErrorActionPreference='Stop'
if($Repository -notmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_.-]{1,100}$'){throw 'Use owner/repository.'}
$gh221=(Get-Command gh -ErrorAction SilentlyContinue).Source
if(!$gh221){$gh221=Join-Path $PSScriptRoot 'tools\github-cli\bin\gh.exe'}
& $gh221 auth status
if($LASTEXITCODE){throw 'Sign in with gh auth login before publishing.'}
$commit221=git -C $SourceDirectory rev-parse HEAD
if($LASTEXITCODE){throw 'The source directory must contain a committed Git repository.'}
$dirty221=git -C $SourceDirectory status --porcelain
if($dirty221){throw 'Commit the reviewed source before publishing.'}
& $gh221 api ('repos/'+$Repository+'/commits/'+$commit221) --silent
if($LASTEXITCODE){throw 'Push the matching source commit before creating its release.'}
$manifestName221=if(Test-Path -LiteralPath (Join-Path $SignedUpdateDirectory 'update-v2.json')){'update-v2.json'}else{'update.json'}
$manifest221=Get-Content -LiteralPath (Join-Path $SignedUpdateDirectory $manifestName221) -Raw | ConvertFrom-Json
if($manifest221.Channel -ne $Channel -or $manifest221.File -ne (Split-Path -Leaf $Installer) -or $manifest221.SHA256 -ne (Get-FileHash -LiteralPath $Installer).Hash){throw 'Release assets do not match the signed manifest.'}
$notes221=Join-Path $SignedUpdateDirectory 'release-notes.md'
@"
> 本软件仅为个人 AI 学习与兴趣研究而制作，切勿用于日常游戏或长期使用。

$($manifest221.Notes)

源码和第三方组件许可见仓库的 LICENSE 与 THIRD_PARTY_NOTICES.md。
"@ | Set-Content -LiteralPath $notes221 -Encoding utf8
$arguments221=@('release','create',$manifest221.Tag,'--repo',$Repository,'--target',$commit221,'--draft','--title',('PhainonLauncher '+$manifest221.Version),'--notes-file',$notes221,$Installer,(Join-Path $SignedUpdateDirectory 'update.json'),(Join-Path $SignedUpdateDirectory 'update.sig'),(Join-Path $SignedUpdateDirectory 'SHA256SUMS.txt'))
if($manifestName221 -eq 'update-v2.json'){$arguments221+=(Join-Path $SignedUpdateDirectory 'update-v2.json');$arguments221+=(Join-Path $SignedUpdateDirectory 'update-v2.sig')}
foreach($delta221 in $manifest221.Deltas){
    if(!$DeltaDirectory -or $delta221.File -ne (Split-Path -Leaf $delta221.File)){throw 'A safe delta asset directory is required.'}
    $deltaFile221=Join-Path $DeltaDirectory $delta221.File
    if($delta221.SHA256 -ne (Get-FileHash -LiteralPath $deltaFile221).Hash -or $delta221.Size -ne (Get-Item -LiteralPath $deltaFile221).Length){throw 'Delta asset differs from the signed manifest.'}
    (($delta221.SHA256)+'  '+$delta221.File) | Add-Content -LiteralPath (Join-Path $SignedUpdateDirectory 'SHA256SUMS.txt') -Encoding ascii
    $arguments221+=$deltaFile221
    if($StandaloneDeltaDirectory){
        $standalone221=Join-Path $StandaloneDeltaDirectory ([IO.Path]::GetFileNameWithoutExtension($delta221.File)+'.exe')
        if((Get-Item -LiteralPath $standalone221).VersionInfo.ProductVersion -ne $manifest221.Version){throw 'Standalone updater target version mismatch.'}
        ((Get-FileHash -LiteralPath $standalone221).Hash+'  '+(Split-Path -Leaf $standalone221)) | Add-Content -LiteralPath (Join-Path $SignedUpdateDirectory 'SHA256SUMS.txt') -Encoding ascii
        $arguments221+=$standalone221
    }
}
if($Channel -eq 'preview'){$arguments221+='--prerelease'}
& $gh221 @arguments221
if($LASTEXITCODE){throw 'Release draft upload failed. The update index has not been changed.'}
if(!$Publish){Write-Output 'Release draft uploaded. The update index is unchanged until publication.';return}
& $gh221 release edit $manifest221.Tag --repo $Repository --draft=false
if($LASTEXITCODE){throw 'Release publication failed. The update index has not been changed.'}
$index221=Join-Path $SourceDirectory ('updates\'+$Channel)
New-Item -ItemType Directory -Path $index221 -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $SignedUpdateDirectory 'update.json') -Destination (Join-Path $index221 'latest.json') -Force
Copy-Item -LiteralPath (Join-Path $SignedUpdateDirectory 'update.sig') -Destination (Join-Path $index221 'latest.sig') -Force
if($manifestName221 -eq 'update-v2.json'){foreach($ext23 in @('json','sig')){Copy-Item -LiteralPath (Join-Path $SignedUpdateDirectory ('update-v2.'+$ext23)) -Destination (Join-Path $index221 ('latest-v2.'+$ext23)) -Force}}
$releaseVersion221=[version]$manifest221.Version
if([Math]::Max(0,$releaseVersion221.Build) -eq 0 -and [Math]::Max(0,$releaseVersion221.Revision) -eq 0){
    Copy-Item -LiteralPath (Join-Path $SignedUpdateDirectory 'update.json') -Destination (Join-Path $index221 'latest-major.json') -Force
    Copy-Item -LiteralPath (Join-Path $SignedUpdateDirectory 'update.sig') -Destination (Join-Path $index221 'latest-major.sig') -Force
    if($manifestName221 -eq 'update-v2.json'){foreach($ext23 in @('json','sig')){Copy-Item -LiteralPath (Join-Path $SignedUpdateDirectory ('update-v2.'+$ext23)) -Destination (Join-Path $index221 ('latest-major-v2.'+$ext23)) -Force}}
}
git -C $SourceDirectory add -- ('updates/'+$Channel+'/latest.json') ('updates/'+$Channel+'/latest.sig')
if(Test-Path -LiteralPath (Join-Path $index221 'latest-major.json')){git -C $SourceDirectory add -- ('updates/'+$Channel+'/latest-major.json') ('updates/'+$Channel+'/latest-major.sig')}
if($manifestName221 -eq 'update-v2.json'){git -C $SourceDirectory add -- ('updates/'+$Channel+'/latest-v2.json') ('updates/'+$Channel+'/latest-v2.sig');if(Test-Path -LiteralPath (Join-Path $index221 'latest-major-v2.json')){git -C $SourceDirectory add -- ('updates/'+$Channel+'/latest-major-v2.json') ('updates/'+$Channel+'/latest-major-v2.sig')}}
git -C $SourceDirectory commit -m ('Publish signed update index for '+$manifest221.Version)
if($LASTEXITCODE){throw 'The release is published, but committing its update index failed.'}
git -C $SourceDirectory push origin main
if($LASTEXITCODE){throw 'The release is published, but pushing its update index failed.'}
