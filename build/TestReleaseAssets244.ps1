[CmdletBinding()]
param([Parameter(Mandatory)][string]$Release)
$ErrorActionPreference='Stop'
$releasePath=[IO.Path]::GetFullPath($Release)
$baseline=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ReleaseAssets244.json') -Raw | ConvertFrom-Json
foreach($entry in $baseline.Files) {
    $file=Join-Path $releasePath $entry.Path
    if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing distribution asset: $($entry.Path)"}
    if((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $entry.SHA256){throw "Distribution asset differs from the recorded release baseline: $($entry.Path)"}
}
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $releasePath 'PhainonLauncher.dll')))
foreach($entry in $baseline.Embedded) {
    $stream=$assembly.GetManifestResourceStream($entry.Name)
    if(!$stream){throw "Missing embedded resource: $($entry.Name)"}
    try {
        $hash=[Security.Cryptography.SHA256]::HashData($stream)
        if([Convert]::ToHexString($hash) -ne $entry.SHA256){throw "Embedded resource differs from complete artwork catalog: $($entry.Name)"}
    } finally {$stream.Dispose()}
}
$stream=$assembly.GetManifestResourceStream('Phainon.WishArtwork')
$zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Read)
try {
    $reader=[IO.StreamReader]::new($zip.GetEntry('catalog.json').Open())
    try {$catalog=$reader.ReadToEnd() | ConvertFrom-Json}finally{$reader.Dispose()}
    if($catalog.items.Count -lt 700){throw 'Character/weapon catalog is incomplete or a placeholder.'}
    $portraits=@($catalog.items|Where-Object {![string]::IsNullOrWhiteSpace($_.image)})
    foreach($item in $portraits){if(!$zip.GetEntry($item.image)){throw "Missing portrait: $($item.id) $($item.image)"}}
    $characters=@($catalog.items|Where-Object {$_.rank -ge 4 -and $_.kind -eq 'character'})
    if($characters.Count -lt 200 -or $characters.Where({[string]::IsNullOrWhiteSpace($_.image)}).Count -gt 0){throw 'Four-star and five-star character portraits are incomplete.'}
    Write-Output "PASS $($baseline.Files.Count) release assets; $($catalog.items.Count) catalog records; $($characters.Count) four/five-star character portraits; $($portraits.Count) referenced image files; no missing image files."
} finally {$zip.Dispose();$stream.Dispose()}
