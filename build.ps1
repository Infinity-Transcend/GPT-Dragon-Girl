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
$common += "/resource:$root\src\NightControls.xaml,Lunaria.NightControls.xaml"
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
    $common += "/resource:$($pose.FullName),art.$($pose.Name)"
}
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object FullName)
$sources += $versionSource
$exe = Join-Path $build 'GPT-Dragon-Girl.exe'
& $compiler @common /target:winexe "/out:$exe" @sources
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
if ($Check) {
    $checks = @(Get-ChildItem -LiteralPath (Join-Path $root 'tests') -Filter '*.cs' | ForEach-Object FullName)
    & $compiler @common /target:exe /main:Lunaria.Checks "/out:$build\Lunaria.Checks.exe" @sources @checks
    if ($LASTEXITCODE -ne 0) { throw 'Checks build failed.' }
    & "$build\Lunaria.Checks.exe" "$build\checks.txt" "$build\previews"
    if ($LASTEXITCODE -ne 0) { throw 'A regression check failed.' }
}
if ($Package) {
    & (Join-Path $root 'scripts\package.ps1')
}
Write-Output $exe
