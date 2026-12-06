[CmdletBinding()]
param([string]$Destination='build/qa-2.4.1/rules/fixtures')
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
foreach($game in @(@('genshin','genshin'),@('starrail','hsr'),@('zenless','zzz'),@('petit','petitplanet'))){
    $feed='https://gachafeed.moe/zh/'+$game[1]+'/codes/'
    [IO.File]::WriteAllText((Join-Path ([IO.Path]::GetFullPath($Destination)) ($game[0]+'-feed.html')),(Invoke-WebRequest -Uri $feed -TimeoutSec 25).Content)
    $parser=if($game[0] -eq 'petit'){'petit'}else{'regions'}
    $source=if($parser -eq 'petit'){'https://petitplanetdb.com/zh-cn/events'}else{'https://gachage.win/zh/'+$game[1]+'/codes/'}
    [IO.File]::WriteAllText((Join-Path ([IO.Path]::GetFullPath($Destination)) ($game[0]+'-'+$parser+'.html')),(Invoke-WebRequest -Uri $source -TimeoutSec 25).Content)
}
Write-Output 'Downloaded public source fixtures locally. Do not commit third-party page snapshots or local account state.'
