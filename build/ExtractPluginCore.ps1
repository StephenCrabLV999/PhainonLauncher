param(
    [Parameter(Mandatory)][string]$Bundle,
    [Parameter(Mandatory)][string]$Destination
)

$ErrorActionPreference = 'Stop'
$bytes = [IO.File]::ReadAllBytes($Bundle)
$signature = '8B1202B96A612038727B930214D7A03213F5B9E6EFAE3318EE3B2DCE24B36AAE'
$position = [Convert]::ToHexString($bytes).IndexOf($signature, [StringComparison]::Ordinal)
if ($position -lt 16) { throw 'Plugin bundle marker is missing.' }
$offset = [BitConverter]::ToInt64($bytes, [int]($position / 2) - 8)
$stream = [IO.MemoryStream]::new($bytes)
$reader = [IO.BinaryReader]::new($stream)
$required = @('unlockfps_cli.dll', 'Milki.Extensions.Threading.dll', 'unlockfps.dll')
$copied = @()
try {
    $stream.Position = $offset
    $major = $reader.ReadUInt32()
    $null = $reader.ReadUInt32()
    $count = $reader.ReadInt32()
    $null = $reader.ReadString()
    if ($major -ne 6 -or $count -lt 2 -or $count -gt 1000) { throw 'Unsupported plugin bundle format.' }
    $stream.Position += 40
    for ($i = 0; $i -lt $count; $i++) {
        $entryOffset = $reader.ReadInt64()
        $length = $reader.ReadInt64()
        $stored = $reader.ReadInt64()
        $null = $reader.ReadByte()
        $name = $reader.ReadString()
        if ($name -notin $required) { continue }
        $resume = $stream.Position
        $stream.Position = $entryOffset
        if ($stored -gt 0) {
            $compressed = [IO.MemoryStream]::new($reader.ReadBytes([int]$stored))
            $inflate = [IO.Compression.DeflateStream]::new($compressed, [IO.Compression.CompressionMode]::Decompress)
            $output = [IO.MemoryStream]::new()
            try {
                $inflate.CopyTo($output)
                $data = $output.ToArray()
            }
            finally {
                $inflate.Dispose()
                $compressed.Dispose()
                $output.Dispose()
            }
        } else {
            $data = $reader.ReadBytes([int]$length)
        }
        if ($data.Length -ne $length) { throw "Invalid plugin assembly: $name" }
        [IO.File]::WriteAllBytes((Join-Path $Destination $name), $data)
        $copied += $name
        $stream.Position = $resume
    }
    if ($copied.Length -ne $required.Length) { throw 'Missing plugin core assembly.' }
}
finally { $reader.Dispose() }

$guiPath = Join-Path $Destination 'unlockfps.dll'
$gui = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($guiPath))
$components = [ordered]@{
    'Unlocker-YSR.dll' = 'Unlocker-YSR.dll'
    'Sr_Fov_Changer.dll' = 'UtilityUlk1.dll'
    'wTE_ysr251210b.exe' = 'wTE_ysr251210b.exe'
    'ys_adv_addon.dll' = 'ulk_ysr_tools\genshin_advan_tol.dll'
    'Sr_adv_addon.dll' = 'ulk_ysr_tools\hksr_advan_tol.dll'
}
foreach ($name in $components.Keys) {
    $resource = $gui.GetManifestResourceStream("UnlockFps.Gui.Resources.$name")
    if ($null -eq $resource) { throw "Missing plugin resource: $name" }
    try {
        $output = [IO.File]::Create((Join-Path $Destination $components[$name]))
        try { $resource.CopyTo($output) }
        finally { $output.Dispose() }
    }
    finally { $resource.Dispose() }
}
Remove-Item -LiteralPath $guiPath
