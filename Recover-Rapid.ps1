#requires -Version 5.1
<#
.SYNOPSIS
Backs up Rapid settings and disables hidden startup, without removing downloads or history.
.EXAMPLE
.\Recover-Rapid.ps1
.EXAMPLE
.\Recover-Rapid.ps1 -StopRunning
.NOTES
Use only when Rapid cannot show its window. Rebuild/reinstall to use the source fixes.
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Medium')]
param([switch]$StopRunning)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
try {
    if ($env:OS -ne 'Windows_NT') { throw 'Run this recovery script on Windows.' }
    $session = (Get-Process -Id $PID).SessionId
    $running = @(Get-Process -Name 'Rapid.App' -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $session })
    if ($running.Count -gt 0) {
        if (-not $StopRunning) { throw 'Rapid is running. Exit it using the tray/Task Manager, or explicitly use -StopRunning. Force-stopping may lose the latest uncheckpointed progress.' }
        Write-Warning 'Force-stopping Rapid may lose recent uncheckpointed progress. Existing downloaded files are not deleted.'
        foreach ($process in $running) {
            if ($PSCmdlet.ShouldProcess("Rapid.App PID $($process.Id)", 'Force stop')) {
                Stop-Process -Id $process.Id -Force -ErrorAction Stop
                $process.WaitForExit(5000) | Out-Null
            } else { throw 'Recovery cancelled; Rapid must be closed before editing settings.' }
        }
    }
    $paths = New-Object 'System.Collections.Generic.List[string]'
    $paths.Add((Join-Path $env:LOCALAPPDATA 'Rapid\settings.json'))
    $packages = Join-Path $env:LOCALAPPDATA 'Packages'
    if (Test-Path -LiteralPath $packages) {
        Get-ChildItem -LiteralPath $packages -Directory -Filter '*Rapid*' | ForEach-Object {
            $candidate = Join-Path $_.FullName 'LocalState\Rapid\settings.json'
            if (Test-Path -LiteralPath $candidate -PathType Leaf) { $paths.Add($candidate) }
        }
    }
    $updated = 0
    foreach ($path in ($paths | Select-Object -Unique)) {
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
        if (-not $PSCmdlet.ShouldProcess($path, 'Back up settings and disable hidden-start options')) { continue }
        $settings = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
        if ($null -eq $settings) { throw "Settings file is empty or invalid: $path" }
        $backup = $path + '.backup-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
        Copy-Item -LiteralPath $path -Destination $backup -ErrorAction Stop
        foreach ($entry in @{ StartMinimized = $false; ShowTrayIcon = $true; MinimizeToTray = $false; CloseToTray = $false; BackgroundDownloads = $true }.GetEnumerator()) {
            $settings | Add-Member -NotePropertyName $entry.Key -NotePropertyValue $entry.Value -Force
        }
        $json = $settings | ConvertTo-Json -Depth 64
        [IO.File]::WriteAllText($path, $json, (New-Object Text.UTF8Encoding($false)))
        Write-Host "Updated: $path"
        Write-Host "Backup:  $backup"
        $updated++
    }
    if ($updated -eq 0) { Write-Host 'No settings files changed. Check %LOCALAPPDATA%\Rapid\rapid.log for the startup exception.' }
    Write-Host 'Recovery finished. Rebuild with Run-Rapid.ps1, or rebuild/reinstall the updated MSIX, then launch Rapid normally.'
} catch { Write-Error -Message $_.Exception.Message -ErrorAction Continue; exit 1 }
