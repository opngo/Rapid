# Shared build failure reporting. Dot-source from the build/installer entry points.
function Invoke-RapidDotnetBuild {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Dotnet,
        [Parameter(Mandatory)][string[]]$Arguments,
        [Parameter(Mandatory)][string]$ProjectRoot,
        [Parameter(Mandatory)][string]$LogDirectory
    )
    New-Item -ItemType Directory -Path $LogDirectory -Force | Out-Null
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
    $textLog = Join-Path $LogDirectory "build-$stamp.log"
    $binLog = Join-Path $LogDirectory "build-$stamp.binlog"
    $started = Get-Date
    # Preserve native exit codes instead of letting PowerShell's optional native
    # error preference interrupt the diagnostic collection below.
    $PSNativeCommandUseErrorActionPreference = $false
    & $Dotnet @Arguments '-v:normal' "-bl:$binLog;ProjectImports=None" 2>&1 | Tee-Object -FilePath $textLog | Out-Host
    $buildExitCode = $LASTEXITCODE
    if ($buildExitCode -eq 0) { return }

    Write-Warning "Build failed. Text log: $textLog"
    # XAML's failure hook may run after C# already reported the real failure.
    $coreApiMismatch = Select-String -LiteralPath $textLog -Pattern "error CS(0234|0103|0117).*?(SelectionHighlight|SettingsColor)" -Quiet
    if ($coreApiMismatch) {
        Write-Warning 'The app is compiling against a Core assembly without the current appearance APIs. Replace the complete Rapid.Core and tools source folders, not just Rapid.App, then rebuild with -Clean. The later XamlCompiler/MSB3073 error is secondary.'
    }
    $setupXamlMismatch = Select-String -LiteralPath $textLog -Pattern "error CS0103.*?(Associations|TorrentAssociation|MagnetAssociation|MagnetProtocolAssociation).*Rapid.Setup" -Quiet
    if ($setupXamlMismatch) {
        Write-Warning 'Setup is missing generated association controls. Replace the complete Rapid.Setup folder (including MainWindow.xaml) and tools folder, then rerun Build-Installer.ps1 -Clean. Old WPF markup caches or mixed source versions can cause these missing-name errors; the prune-package fallback messages are not the build failure.'
    }
    Write-Warning "MSBuild binary log: $binLog (may contain local paths/properties; review before sharing)."
    # The SDK's Exec task stops before OutputDeserializer on a non-zero XAML
    # compiler exit. Print and preserve its output JSON, when it exists, rather
    # than only repeating MSB3073. Never mistake an old output for this run.
    $obj = Join-Path $ProjectRoot 'Rapid.App\obj'
    $reports = @(Get-ChildItem -LiteralPath $obj -Filter output.json -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $started.AddSeconds(-2) })
    foreach ($report in $reports) {
        $copy = Join-Path $LogDirectory ("xaml-$stamp-" + [guid]::NewGuid().ToString('N') + '.json')
        Copy-Item -LiteralPath $report.FullName -Destination $copy
        Write-Host "XAML compiler report: $copy" -ForegroundColor Yellow
        try {
            $json = Get-Content -LiteralPath $report.FullName -Raw | ConvertFrom-Json
            $formatted = $json | ConvertTo-Json -Depth 100
            # The complete report is saved even if console output is bounded.
            if ($formatted.Length -gt 24000) { $formatted = $formatted.Substring(0, 24000) + "`n[Console excerpt; full JSON saved above.]" }
            Write-Host $formatted
        } catch { Write-Warning 'Could not parse the XAML report; the original JSON was preserved.' }
    }
    if ($reports.Count -eq 0) {
        Write-Warning 'No fresh XAML output.json was produced. This may be a compiler startup/crash failure, not a reported XAML syntax error. The build logs above are needed to diagnose it.'
    }
    throw "dotnet failed with exit code $buildExitCode. See artifacts\build-logs and the XAML diagnostics above. Packaging/launch stopped."
}

function Clear-RapidBuildIntermediates {
    [CmdletBinding(SupportsShouldProcess)]
    param([Parameter(Mandatory)][string]$ProjectRoot)
    # Fixed repository-owned intermediate folders only; never touch downloaded
    # files, app data, NuGet packages, staging payloads or caller-supplied paths.
    foreach ($project in @('Rapid.App', 'Rapid.Core', 'Rapid.Setup', 'Rapid.Cli')) {
        foreach ($folder in @('bin', 'obj')) {
            $path = Join-Path (Join-Path $ProjectRoot $project) $folder
            if ((Test-Path -LiteralPath $path -PathType Container) -and $PSCmdlet.ShouldProcess($path, 'Remove generated build intermediates')) {
                Remove-Item -LiteralPath $path -Recurse -Force
            }
        }
    }
}
