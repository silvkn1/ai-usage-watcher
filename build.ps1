<#
  Build AI Usage Watcher dengan csc.exe bawaan .NET Framework 4.x (tanpa Visual Studio / NuGet).
  Hasil: dist\AIUsageWatcher.exe + skrip.  -Package : juga buat dist\AIUsageWatcher-<versi>.zip untuk dibagikan.
#>
param(
    [switch]$Package,
    [string]$CertThumbprint = ''
)
$ErrorActionPreference = 'Stop'
$global:ProgressPreference = 'SilentlyContinue'
$root = $PSScriptRoot
$csc  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe .NET Framework 4.x tidak ditemukan.' }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null

$targetExe = Join-Path $dist 'AIUsageWatcher.exe'
Get-ChildItem $dist -Filter '*.old*' -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
if (Test-Path $targetExe) {
    try { Remove-Item $targetExe -Force -ErrorAction Stop }
    catch {
        throw "AIUsageWatcher.exe sedang berjalan. Tutup aplikasi terlebih dahulu sebelum build (penamaan .exe.old dinonaktifkan)."
    }
}

$src = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }

& $csc /nologo /target:winexe /optimize+ /platform:anycpu /langversion:5 `
    "/out:$dist\AIUsageWatcher.exe" `
    "/win32icon:$root\app.ico" `
    "/win32manifest:$root\app.manifest" `
    "/resource:$root\pricing.json,pricing.json" `
    "/resource:$root\app.ico,app.ico" `
    "/resource:$root\companion\vscode-status-bar\package.json,companion-package.json" `
    "/resource:$root\companion\vscode-status-bar\extension.js,companion-extension.js" `
    "/resource:$root\companion\vscode-status-bar\README.md,companion-readme.md" `
    "/resource:$root\companion\vscode-status-bar\icon.png,companion-icon.png" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    /r:System.Net.Http.dll /r:System.Security.dll /r:System.Web.Extensions.dll `
    /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
    $src
if ($LASTEXITCODE -ne 0) { throw "Build gagal (exit $LASTEXITCODE)." }
if (-not [string]::IsNullOrWhiteSpace($CertThumbprint)) {
    $signtool = Get-Command 'signtool.exe' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1
    if (-not $signtool) {
        $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -ExpandProperty FullName -First 1
    }
    if (-not $signtool) { throw 'signtool.exe tidak ditemukan untuk penandatanganan biner.' }
    & $signtool sign /sha1 $CertThumbprint /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $targetExe
    if ($LASTEXITCODE -ne 0) { throw "signtool gagal (exit $LASTEXITCODE)." }
}
$legacyExe = Join-Path $dist 'ClaudeUsageWidget.exe'
if (Test-Path $legacyExe) {
    try { Remove-Item $legacyExe -Force -ErrorAction SilentlyContinue } catch {}
}

$extra = @(
    (Join-Path $root 'statusline\cuw-statusline.sh'),
    (Join-Path $root 'statusline\cuw-statusline.ps1'),
    (Join-Path $root 'statusline\install-statusline.ps1'),
    (Join-Path $root 'install.ps1'),
    (Join-Path $root 'uninstall.ps1'),
    (Join-Path $root 'README.md')
)
foreach ($f in $extra) { Copy-Item $f $dist -Force }
$compSrc = Join-Path $root 'companion'
$distComp = Join-Path $dist 'companion'
if (Test-Path $distComp) { Remove-Item $distComp -Recurse -Force -ErrorAction SilentlyContinue }
if (Test-Path $compSrc) {
    Copy-Item -Path $compSrc -Destination $dist -Recurse -Force
}
$exe = Get-Item "$dist\AIUsageWatcher.exe"
Write-Host ("OK: {0} ({1:N0} KB)" -f $exe.FullName, ($exe.Length / 1KB))

if ($Package) {
    $ver = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe.FullName).FileVersion
    $zip = Join-Path $dist "AIUsageWatcher-$ver.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    # Hanya exe, skrip, README, companion. Tidak pernah config/snapshot/log pengguna.
    $items = @($exe.FullName) + ($extra | ForEach-Object { Join-Path $dist (Split-Path $_ -Leaf) })
    $distComp = Join-Path $dist 'companion'
    if (Test-Path $distComp) { $items += $distComp }
    Compress-Archive -Path $items -DestinationPath $zip
    Write-Host "Paket: $zip"
    # Checksum untuk catatan rilis (bukan tanda tangan penerbit; hanya memudahkan verifikasi unduhan).
    $sums = @($zip, $exe.FullName) | ForEach-Object { (Get-FileHash $_ -Algorithm SHA256).Hash.ToLower() + '  ' + (Split-Path $_ -Leaf) }
    Set-Content -Path (Join-Path $dist 'SHA256SUMS.txt') -Value $sums -Encoding ASCII
    $sums | ForEach-Object { Write-Host "SHA-256  $_" }
}
