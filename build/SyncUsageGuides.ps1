$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$guides=@(
    @('zh-CN','v2/UsageGuide.txt'),
    @('en-US','v2/Assets/Locales/UsageGuide-english.txt'),
    @('ja-JP','v2/Assets/Locales/UsageGuide-japanese.txt'),
    @('ko-KR','v2/Assets/Locales/UsageGuide-korean.txt')
)
foreach($pair in $guides){
    $source=Join-Path $root ('docs/usage-guide.'+$pair[0]+'.md')
    $text=[IO.File]::ReadAllText($source)
    if(([regex]::Matches($text,'(?m)^# ')).Count -ne 12){throw "Usage guide must have 12 indexed sections: $source"}
    [IO.File]::WriteAllText((Join-Path $root $pair[1]),$text,[Text.UTF8Encoding]::new($false))
}
