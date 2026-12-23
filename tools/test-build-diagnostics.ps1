#requires -Version 7.2
# Portable fixture checks, not a Windows XAML/compiler/installer acceptance test.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'Build-Diagnostics.ps1')
foreach ($relative in @('Build-Installer.ps1', 'Run-Rapid.ps1', 'installer/build-packages.ps1', 'tools/Build-Diagnostics.ps1', 'installer/write-third-party-notices.ps1')) {
    $tokens = $null; $errors = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile((Join-Path $root $relative), [ref]$tokens, [ref]$errors)
    if ($errors.Count) { throw ($errors | Out-String) }
}
Write-Host 'PASS: PowerShell build scripts parse'
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('rapid-build-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
try {
    $fake = Join-Path $fixture 'fake-build.ps1'
    @'
$FixtureRoot = $args[0]; $Mode = $args[1]
$reportDir = Join-Path $FixtureRoot 'Rapid.App/obj/Release'
New-Item -ItemType Directory -Path $reportDir -Force | Out-Null
$report = Join-Path $reportDir 'output.json'
'{"LogEntries":[{"Message":"Fixture XAML failure, not a real compiler output"}]}' | Set-Content -LiteralPath $report
if ($Mode -eq 'stale') { (Get-Item -LiteralPath $report).LastWriteTime = (Get-Date).AddMinutes(-10) }
Write-Output 'Fixture build console output'
if ($Mode -eq 'api') { Write-Output "MainWindow.Design.cs(40,86): error CS0234: SelectionHighlight does not exist in Rapid.Core" }
if ($Mode -eq 'success') { exit 0 }
exit 1
'@ | Set-Content -LiteralPath $fake
    $hostExe = (Get-Process -Id $PID).Path
    foreach ($mode in @('fresh', 'stale', 'api', 'success')) {
        $logs = Join-Path $fixture "logs-$mode"
        $failed = $false
        $buildWarnings = @()
        try { Invoke-RapidDotnetBuild -Dotnet $hostExe -Arguments @('-NoProfile', '-File', $fake, $fixture, $mode) -ProjectRoot $fixture -LogDirectory $logs -WarningVariable buildWarnings }
        catch { if ($_.Exception.Message -notlike 'dotnet failed with exit code 1*') { throw }; $failed = $true }
        if ($failed -ne ($mode -ne 'success')) { throw "Wrong build result for $mode" }
        $saved = @(Get-ChildItem -LiteralPath $logs -Filter '*.json')
        if ($saved.Count -ne [int]($mode -in @('fresh', 'api'))) { throw "Incorrect fresh/stale JSON handling: $mode" }
        if (@(Get-ChildItem -LiteralPath $logs -Filter '*.log').Count -ne 1) { throw 'Missing console log' }
        if (($mode -eq 'api') -and (($buildWarnings | Out-String) -notmatch 'Replace the complete Rapid.Core and tools')) { throw 'Missing Core API mismatch diagnosis' }
        Write-Host "PASS: $mode build result, console log and report handling"
    }
    foreach ($dir in @('Rapid.App/bin', 'Rapid.Core/obj', 'Rapid.Setup/bin', 'artifacts/keep', 'downloads/keep')) {
        New-Item -ItemType Directory -Path (Join-Path $fixture $dir) -Force | Out-Null
    }
    Clear-RapidBuildIntermediates -ProjectRoot $fixture -WhatIf
    if (-not (Test-Path (Join-Path $fixture 'Rapid.App/bin'))) { throw 'WhatIf deleted a directory' }
    Clear-RapidBuildIntermediates -ProjectRoot $fixture
    if ((Test-Path (Join-Path $fixture 'Rapid.App/bin')) -or (Test-Path (Join-Path $fixture 'Rapid.Core/obj')) -or (Test-Path (Join-Path $fixture 'Rapid.Setup/bin'))) { throw 'Clean left intermediates' }
    if (-not (Test-Path (Join-Path $fixture 'downloads/keep')) -or -not (Test-Path (Join-Path $fixture 'artifacts/keep'))) { throw 'Clean touched unrelated data' }
    Write-Host 'PASS: clean is scoped to build intermediates and honors WhatIf'
} finally { Remove-Item -LiteralPath $fixture -Recurse -Force }
