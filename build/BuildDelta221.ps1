[CmdletBinding()]
param([Parameter(Mandatory)][string]$BaseRelease,[Parameter(Mandatory)][string]$TargetRelease,[Parameter(Mandatory)][string]$PreviousFinalVersion,[Parameter(Mandatory)][string]$PrivateKey,[Parameter(Mandatory)][string]$Output,[string]$BuilderRelease)
$ErrorActionPreference='Stop'
$root221=Split-Path -Parent $PSScriptRoot
$builder221=if($BuilderRelease){[IO.Path]::GetFullPath($BuilderRelease)}else{Join-Path $root221 'release-2.2.21'}
$output221=[IO.Path]::GetFullPath($Output)
New-Item -ItemType Directory -Path (Split-Path -Parent $output221) -Force | Out-Null
$requestFile221=Join-Path (Split-Path -Parent $output221) ('delta-build-'+[Guid]::NewGuid().ToString('N')+'.json')
@{BaseDirectory=[IO.Path]::GetFullPath($BaseRelease);TargetDirectory=[IO.Path]::GetFullPath($TargetRelease);PreviousFinalVersion=$PreviousFinalVersion;PrivateKey=[IO.Path]::GetFullPath($PrivateKey);Output=$output221} | ConvertTo-Json | Set-Content -LiteralPath $requestFile221 -Encoding utf8
try{
    $app221=Join-Path $builder221 'PhainonLauncher.App.exe';if(!(Test-Path -LiteralPath $app221)){$app221=Join-Path $builder221 'PhainonLauncher.exe'}
    $run221=Start-Process -FilePath $app221 -ArgumentList '--build-delta-221',('"'+$requestFile221+'"') -Wait -PassThru -WindowStyle Hidden
    if($run221.ExitCode){if(Test-Path -LiteralPath ($output221+'.error.txt')){Get-Content -LiteralPath ($output221+'.error.txt')};throw 'Delta package build failed.'}
    Get-Content -LiteralPath ($output221+'.metadata.json')
}finally{Remove-Item -LiteralPath $requestFile221 -ErrorAction SilentlyContinue}
