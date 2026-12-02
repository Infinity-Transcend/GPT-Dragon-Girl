param([switch]$Check, [switch]$Package)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path (Join-Path $framework 'csc.exe'))) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compiler = Join-Path $framework 'csc.exe'
$build = Join-Path $root 'build'
New-Item -ItemType Directory -Path $build -Force | Out-Null
$version = [IO.File]::ReadAllText((Join-Path $root 'VERSION')).Trim()
if ($version -cnotmatch '^(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})$' -or
    ($version.Split('.') | Where-Object { [int]$_ -gt 65534 })) { throw 'VERSION must contain three numeric components between 0 and 65534.' }
$versionSource = Join-Path $build 'Version.g.cs'
[IO.File]::WriteAllText($versionSource, ('[assembly:System.Reflection.AssemblyVersion("{0}.0")]' -f $version))
$manifest = [xml][IO.File]::ReadAllText((Join-Path $root 'app.manifest'))
$manifest.assembly.assemblyIdentity.version = "$version.0"
$manifestPath = Join-Path $build 'app.manifest'
$manifest.Save($manifestPath)
$common = @('/nologo','/langversion:5','/optimize+','/codepage:65001',"/win32manifest:$manifestPath","/win32icon:$root\assets\app.ico","/resource:$root\assets\app.ico,art.app.ico")
$common += "/resource:$root\assets\drag-drape.ps,art.drag-drape.ps"
$common += "/resource:$root\assets\mature-drag-drape.ps,art.mature-drag-drape.ps"
$common += "/resource:$root\assets\mature-carry.ps,art.mature-carry.ps"
$common += "/resource:$root\assets\piano-upright.bank,piano.upright"
$common += "/resource:$root\src\NightControls.xaml,Lunaria.NightControls.xaml"
$sdkRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\UnionMetadata'
$metadata = Get-ChildItem -Path "$sdkRoot\10.*\Windows.winmd" -ErrorAction SilentlyContinue |
    Sort-Object { [version]$_.Directory.Name } -Descending | Select-Object -First 1
if ($metadata) {
    $common += '/define:KUGOU_SMTC'
    $common += "/r:$($metadata.FullName)"
    foreach ($reference in 'System.Runtime','System.Threading.Tasks','System.Runtime.InteropServices.WindowsRuntime','System.Runtime.WindowsRuntime') {
        $common += "/r:$framework\$reference.dll"
    }
}
$web = Join-Path $root 'vendor\WebView2'
foreach ($library in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll') {
    $common += "/r:$web\$library"
    Copy-Item -LiteralPath (Join-Path $web $library) -Destination (Join-Path $build $library) -Force
}
foreach ($platform in 'win-x86','win-x64','win-arm64') {
    $native = "runtimes\$platform\native"
    $destination = New-Item -ItemType Directory -Path (Join-Path $build $native) -Force
    Copy-Item -LiteralPath (Join-Path $web "$native\WebView2Loader.dll") -Destination $destination.FullName -Force
}
$licenses = New-Item -ItemType Directory -Path (Join-Path $build 'licenses\WebView2') -Force
foreach ($notice in 'LICENSE.txt','NOTICE.txt') {
    Copy-Item -LiteralPath (Join-Path $web $notice) -Destination $licenses.FullName -Force
}
foreach ($reference in 'System','System.Core','System.Xml','System.Xaml','System.Drawing','System.Windows.Forms','System.Net.Http','System.Web.Extensions') {
    $common += "/r:$framework\$reference.dll"
}
foreach ($reference in 'WindowsBase','PresentationCore','PresentationFramework','UIAutomationTypes','UIAutomationProvider','UIAutomationClient') {
    $common += "/r:$framework\WPF\$reference.dll"
}
foreach ($pose in (Get-ChildItem -LiteralPath "$root\assets" -Filter '*.png' -File | Sort-Object Name)) {
    if ($pose.Name -eq 'mature-carry-sequence.png' -or $pose.Name -match '^mature-pace-(plain|lantern|posy|mail)-(front|back)\.png$') { continue }
    $common += "/resource:$($pose.FullName),art.$($pose.Name)"
}
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object FullName)
$sources += $versionSource
$stickerFiles = & (Join-Path $root 'scripts\sticker-files.ps1')
foreach ($relative in $stickerFiles) {
    $target = Join-Path $build $relative
    $source = Get-Item -LiteralPath (Join-Path $root $relative)
    $existing = Get-Item -LiteralPath $target -ErrorAction SilentlyContinue
    if (!$existing -or $existing.Length -ne $source.Length -or $existing.LastWriteTimeUtc -ne $source.LastWriteTimeUtc) {
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy($source.FullName, $target, $true)
    }
}
$exe = Join-Path $build 'GPT-Dragon-Girl.exe'
function Invoke-DragonCompiler([string]$name, [string[]]$arguments) {
    # The embedded sprite catalog exceeds the Windows process command line limit.
    $response = Join-Path $build ($name + '.rsp')
    $quoted = @($arguments | ForEach-Object { '"' + $_ + '"' })
    [IO.File]::WriteAllLines($response, [string[]]$quoted, [Text.Encoding]::UTF8)
    & $compiler ('@' + $response)
    if ($LASTEXITCODE -ne 0) { throw "$name build failed." }
}
Invoke-DragonCompiler 'Application' ($common + @('/target:winexe', "/out:$exe") + $sources)
if ($Check) {
    $checks = @(Get-ChildItem -LiteralPath (Join-Path $root 'tests') -Filter '*.cs' | ForEach-Object FullName)
    Invoke-DragonCompiler 'Checks' ($common + @('/target:exe', '/main:Lunaria.Checks', "/out:$build\Lunaria.Checks.exe") + $sources + $checks)
    & "$build\Lunaria.Checks.exe" "$build\checks.txt" "$build\previews"
    if ($LASTEXITCODE -ne 0) { throw 'A regression check failed.' }
}
if ($Package) {
    & (Join-Path $root 'scripts\package.ps1')
}
Write-Output $exe
