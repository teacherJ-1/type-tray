param(
    [string]$OutDir = (Join-Path (Split-Path $PSScriptRoot -Parent) 'dist'),
    [switch]$IncludeTests,
    [string]$TestOutDir = (Join-Path (Split-Path $PSScriptRoot -Parent) 'build-tests')
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$src = Join-Path $root 'src'
$tests = Join-Path $root 'tests'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw "Cannot find .NET Framework csc.exe under $env:WINDIR" }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$trayExe = Join-Path $OutDir 'TypeTray.exe'
$cliExe = Join-Path $OutDir 'keyboard-text.exe'
$manifest = Join-Path $src 'Tray.manifest'
& $csc /nologo /warnaserror+ /optimize+ /codepage:65001 /target:winexe /main:TrayEntry "/win32manifest:$manifest" "/out:$trayExe" (Join-Path $src 'TrayEntry.cs') (Join-Path $src 'TrayAssemblyInfo.cs') (Join-Path $src 'TextSanitizer.cs') (Join-Path $src 'Localization.cs') (Join-Path $src 'SketchbookUI.cs') (Join-Path $src 'TrayTypingContext.cs') (Join-Path $src 'HotkeyWindow.cs') (Join-Path $src 'MouseClickWatcher.cs') (Join-Path $src 'NativeKeyboard.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $csc /nologo /warnaserror+ /optimize+ /codepage:65001 /target:exe /main:CommandLine "/win32manifest:$manifest" "/out:$cliExe" (Join-Path $src 'CliAssemblyInfo.cs') (Join-Path $src 'TextSanitizer.cs') (Join-Path $src 'CommandLine.cs') (Join-Path $src 'NativeKeyboard.cs') (Join-Path $src 'KeyboardTextTool.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if ($IncludeTests) {
    New-Item -ItemType Directory -Force -Path $TestOutDir | Out-Null
    $verifyTray = Join-Path $TestOutDir 'VerifyTrayRevision.exe'
    & $csc /nologo /warnaserror+ /optimize+ /codepage:65001 /target:exe /main:VerifyTrayRevision "/out:$verifyTray" (Join-Path $tests 'VerifyTrayRevision.cs') (Join-Path $src 'TrayAssemblyInfo.cs') (Join-Path $src 'TextSanitizer.cs') (Join-Path $src 'Localization.cs') (Join-Path $src 'SketchbookUI.cs') (Join-Path $src 'TrayTypingContext.cs') (Join-Path $src 'HotkeyWindow.cs') (Join-Path $src 'MouseClickWatcher.cs') (Join-Path $src 'NativeKeyboard.cs') (Join-Path $src 'KeyboardTextTool.cs')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    $verifyInput = Join-Path $TestOutDir 'VerifyInputWindow.exe'
    & $csc /nologo /warnaserror+ /optimize+ /codepage:65001 /target:exe /main:VerifyInputWindow "/out:$verifyInput" (Join-Path $tests 'VerifyInputWindow.cs') (Join-Path $src 'TrayAssemblyInfo.cs') (Join-Path $src 'TextSanitizer.cs') (Join-Path $src 'Localization.cs') (Join-Path $src 'SketchbookUI.cs') (Join-Path $src 'TrayTypingContext.cs') (Join-Path $src 'HotkeyWindow.cs') (Join-Path $src 'MouseClickWatcher.cs') (Join-Path $src 'NativeKeyboard.cs')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
$hashLines = foreach ($file in @($trayExe, $cliExe)) { $h = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant(); "$h  $(Split-Path $file -Leaf)" }
[System.IO.File]::WriteAllText((Join-Path $OutDir 'SHA256SUMS.txt'), (($hashLines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding($false)))
Write-Host 'Build succeeded.' -ForegroundColor Green
Get-ChildItem -LiteralPath $OutDir -File | Select-Object Name, Length | Format-Table -AutoSize

