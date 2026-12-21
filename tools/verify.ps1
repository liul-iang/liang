$ErrorActionPreference = 'Stop'
$base = Split-Path -Parent $PSScriptRoot
$items = Get-Content -LiteralPath (Join-Path $base 'SHA256SUMS.txt') -Encoding UTF8
foreach ($item in $items) {
    if ($item -notmatch '^([a-f0-9]{64})  (.+)$') { throw 'Invalid manifest' }
    $expected = $Matches[1]
    $relative = $Matches[2]
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $base $relative)).Hash
    if ($actual -ne $expected) { throw "Hash mismatch - $relative" }
}
Write-Output "Verified $($items.Count) files."
