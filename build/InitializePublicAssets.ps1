$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$assets=Join-Path $root 'v2\Assets'
New-Item -ItemType Directory -Path $assets -Force | Out-Null
Add-Type -AssemblyName System.Drawing
function Write-Placeholder221([string]$Name,[string]$Text,[int]$Width=256,[int]$Height=256) {
    $file=Join-Path $assets $Name
    if(Test-Path -LiteralPath $file){return}
    $bitmap=[Drawing.Bitmap]::new($Width,$Height);$graphics=[Drawing.Graphics]::FromImage($bitmap)
    $gradient=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new($Width,$Height),[Drawing.Color]::FromArgb(41,55,82),[Drawing.Color]::FromArgb(113,147,186))
    $font=[Drawing.Font]::new('Segoe UI',[single]($Height/4),[Drawing.FontStyle]::Bold)
    $format=[Drawing.StringFormat]::new();$format.Alignment='Center';$format.LineAlignment='Center'
    try {$graphics.FillRectangle($gradient,0,0,$Width,$Height);$graphics.DrawString($Text,$font,[Drawing.Brushes]::White,[Drawing.RectangleF]::new(0,0,$Width,$Height),$format);$bitmap.Save($file,$(if($Name.EndsWith('.jpg')){[Drawing.Imaging.ImageFormat]::Jpeg}else{[Drawing.Imaging.ImageFormat]::Png}))}
    finally{$format.Dispose();$font.Dispose();$gradient.Dispose();$graphics.Dispose();$bitmap.Dispose()}
}
foreach($icon in @(@('logo.png','P'),@('genshin.png','GI'),@('rail.png','SR'),@('zenless.png','ZZZ'),@('petit.png','PP'))){Write-Placeholder221 $icon[0] $icon[1]}
foreach($index in 1..5){Write-Placeholder221 ('icon-'+$index+'.png') 'P'}
$resources231=Join-Path $assets 'Resources231'
New-Item -ItemType Directory -Path $resources231 -Force | Out-Null
foreach($resource231 in @(@('gi-currency','P'),@('gi-tickets','F'),@('gi-premium','C'),@('hsr-currency','J'),@('hsr-tickets','T'),@('hsr-premium','S'))){Write-Placeholder221 ('Resources231\'+$resource231[0]+'.png') $resource231[1]}
foreach($background in @(@('genshin.jpg','GENSHIN'),@('rail.jpg','STAR RAIL'),@('zenless-background.png','ZENLESS'),@('petit-background.png','PETIT PLANET'))){Write-Placeholder221 $background[0] $background[1] 1280 720}
foreach($name in @('launcher','genshin','rail','zenless','petit')){
    $file=Join-Path $assets ($name+'.ico');if(Test-Path -LiteralPath $file){continue}
    $png=if($name -eq 'launcher'){'logo'}else{$name};$bitmap=[Drawing.Bitmap]::new((Join-Path $assets ($png+'.png')))
    $icon=[Drawing.Icon]::FromHandle($bitmap.GetHicon());$output=[IO.File]::Create($file)
    try{$icon.Save($output)}finally{$output.Dispose();$icon.Dispose();$bitmap.Dispose()}
}
$art=Join-Path $root 'src\WishArtwork.zip'
if(!(Test-Path -LiteralPath $art)){
    $zip=[IO.Compression.ZipFile]::Open($art,[IO.Compression.ZipArchiveMode]::Create)
    try{$entry=$zip.CreateEntry('catalog.json');$writer=[IO.StreamWriter]::new($entry.Open());try{$writer.Write('{"items":[]}')}finally{$writer.Dispose()}}finally{$zip.Dispose()}
}
$banners=Join-Path $root 'src\WishBanners.json'
if(!(Test-Path -LiteralPath $banners)){'{"sources":[],"genshin":[],"rail":[]}' | Set-Content -LiteralPath $banners -Encoding utf8}
