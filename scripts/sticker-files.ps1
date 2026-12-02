# Return the fixed set of project files used by both a developer build and a portable package.
$root = Split-Path -Parent $PSScriptRoot
$catalog = Join-Path $root 'stickers\catalog.txt'
$seen = @{}
'stickers/catalog.txt'
foreach ($name in [IO.File]::ReadAllLines($catalog)) {
    if ($name -cnotmatch '^\d{2}-\w+/([0-9]{3})-[\w\uFF01\uFF1F]+\.png$') { throw "Invalid sticker entry: $name" }
    $id = [int]$Matches[1]
    if ($id -lt 1 -or $id -gt 500 -or $seen.ContainsKey($id)) { throw "Invalid or duplicate sticker id: $id" }
    $seen[$id] = $true
    "stickers/$name"
}
if ($seen.Count -ne 500) { throw 'The sticker catalog is incomplete.' }
