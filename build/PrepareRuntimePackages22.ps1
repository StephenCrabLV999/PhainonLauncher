[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$packageCache22=Join-Path $PSScriptRoot 'qa-2.2-installer\official-downloads'
New-Item -ItemType Directory -Path $packageCache22 -Force | Out-Null
$packages22=@()
foreach($major22 in @('10.0','8.0')) {
    $metadata22=Invoke-RestMethod -Uri "https://builds.dotnet.microsoft.com/dotnet/release-metadata/$major22/releases.json"
    $runtime22=$metadata22.releases | Where-Object {$_.runtime.version -eq $metadata22.'latest-runtime'} | Select-Object -First 1
    $exe22=$runtime22.runtime.files | Where-Object {$_.rid -eq 'win-x64' -and $_.name -match '^dotnet-runtime-.*\.exe$'} | Select-Object -First 1
    if(!$exe22){throw 'Official runtime metadata is incomplete.'}
    $packages22+=@{Id=if($major22 -eq '10.0'){'net10'}else{'net8'};Name=".NET $($major22.Split('.')[0]) x64 Runtime";Version=$runtime22.runtime.version;Url=$exe22.url;SHA512=$exe22.hash;Required=($major22 -eq '10.0')}
}
$packages22+=@{Id='vc';Name='Microsoft Visual C++ x64 Runtime';Version='14.x';Url='https://aka.ms/vs/17/release/vc_redist.x64.exe';Required=$true}
$packages22+=@{Id='appsdk';Name='Windows App SDK 2.2 Runtime · x64';Version='2.2.0';Url='https://aka.ms/windowsappsdk/2.2/2.2.0/windowsappruntimeinstall-x64.exe';Required=$true}
foreach($package22 in $packages22) {
    $download22=Join-Path $packageCache22 ($package22.Id+'-'+$package22.Version+'.exe')
    if(!(Test-Path -LiteralPath $download22)){Invoke-WebRequest -Uri $package22.Url -OutFile $download22}
    $digest22=(Get-FileHash -LiteralPath $download22 -Algorithm SHA512).Hash
    if($package22.SHA512 -and $digest22 -ne $package22.SHA512){throw "Official hash mismatch: $($package22.Id)"}
    $signature22=Get-AuthenticodeSignature -LiteralPath $download22
    if($signature22.Status -ne 'Valid' -or $signature22.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation'){throw "Invalid Microsoft signature: $($package22.Id)"}
    $package22.SHA512=$digest22
    $package22.Size=(Get-Item -LiteralPath $download22).Length
    $resolved22=Invoke-WebRequest -Uri $package22.Url -Method Head
    $finalUrl22=$resolved22.BaseResponse.RequestMessage.RequestUri.AbsoluteUri
    if($finalUrl22){$package22.Url=$finalUrl22}
}
$packages22 | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $PSScriptRoot '..\v2\Assets\RuntimePackages22.json') -Encoding utf8
$packages22 | Select-Object Id,Version,Size
