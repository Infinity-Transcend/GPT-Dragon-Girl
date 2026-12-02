$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$version=[IO.File]::ReadAllText((Join-Path $root 'VERSION')).Trim()
$exe=Join-Path $root 'build\GPT-Dragon-Girl.exe'
if([Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString() -cne "$version.0"){throw 'Build version does not match VERSION.'}

# Deliberately name every file. User profiles, local tool output and test fixtures never participate.
$files=[ordered]@{
    'GPT-Dragon-Girl.exe'=$exe
    'LICENSE'=(Join-Path $root 'LICENSE')
    'README.md'=(Join-Path $root 'README.md')
    'Microsoft.Web.WebView2.Core.dll'=(Join-Path $root 'vendor\WebView2\Microsoft.Web.WebView2.Core.dll')
    'Microsoft.Web.WebView2.Wpf.dll'=(Join-Path $root 'vendor\WebView2\Microsoft.Web.WebView2.Wpf.dll')
    'vendor/WebView2/LICENSE.txt'=(Join-Path $root 'vendor\WebView2\LICENSE.txt')
    'vendor/WebView2/NOTICE.txt'=(Join-Path $root 'vendor\WebView2\NOTICE.txt')
}
foreach($cpu in 'win-x86','win-x64','win-arm64'){
    $name="runtimes/$cpu/native/WebView2Loader.dll"
    $files.Add($name,(Join-Path $root "vendor\WebView2\$name"))
}

foreach($relative in (& (Join-Path $PSScriptRoot 'sticker-files.ps1'))){
    $files.Add($relative,(Join-Path $root $relative))
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dist=[IO.Directory]::CreateDirectory((Join-Path $root 'dist')).FullName
$name="GPT-Dragon-Girl-v$version-windows.zip"
$path=Join-Path $dist $name
$staging=Join-Path $dist ([guid]::NewGuid().ToString('N')+'.tmp')
try {
    $zip=[IO.Compression.ZipFile]::Open($staging,[IO.Compression.ZipArchiveMode]::Create)
    try{
        foreach($entry in $files.Keys){
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$files[$entry],$entry,[IO.Compression.CompressionLevel]::Optimal)
        }
    }finally{$zip.Dispose()}
    $zip=[IO.Compression.ZipFile]::OpenRead($staging)
    try{
        if($zip.Entries.Count -ne $files.Count){throw 'Unexpected package contents.'}
        foreach($entry in $zip.Entries){
            $expected=(Get-FileHash -LiteralPath $files[$entry.FullName]).Hash
            $stream=$entry.Open()
            try{$actual=(Get-FileHash -InputStream $stream).Hash}finally{$stream.Dispose()}
            if($expected -ne $actual){throw "Checksum mismatch: $($entry.FullName)"}
        }
    }finally{$zip.Dispose()}
    [IO.File]::Copy($staging,$path,$true)
    $hash=(Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$path.sha256","$hash  $name`n",[Text.Encoding]::ASCII)
}finally{if([IO.File]::Exists($staging)){[IO.File]::Delete($staging)}}
Write-Output $path
