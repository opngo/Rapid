#requires -Version 5.1
<#
.SYNOPSIS
Builds and launches Rapid from this source folder on Windows.
.EXAMPLE
.\Run-Rapid.ps1
.EXAMPLE
.\Run-Rapid.ps1 -Configuration Debug
.EXAMPLE
.\Run-Rapid.ps1 -NoBuild
.NOTES
Requires the x64 .NET 10 SDK and Windows WinUI development prerequisites.
Does not install software, elevate privileges, or change execution policy.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$NoBuild,
    [switch]$Clean
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools\Build-Diagnostics.ps1')

try {
    if ($env:OS -ne 'Windows_NT') {
        throw 'Rapid is a Windows desktop app. Run this script on Windows, not Linux/WSL or macOS.'
    }
    if (-not [Environment]::Is64BitOperatingSystem) {
        throw 'This project targets Windows x64; a 64-bit Windows installation is required.'
    }

    $project = Join-Path $PSScriptRoot 'Rapid.App\Rapid.App.csproj'
    $output = Join-Path $PSScriptRoot ("artifacts\run\{0}" -f $Configuration)
    $executable = Join-Path $output 'Rapid.App.exe'
    if (-not (Test-Path -LiteralPath $project -PathType Leaf)) {
        throw 'Source files were not found. Keep Run-Rapid.ps1 at the root of the extracted source folder.'
    }

    if ($Clean -and $NoBuild) { throw 'Use -Clean with a build, not -NoBuild.' }
    if (-not $NoBuild) {
        if ($Clean) { Clear-RapidBuildIntermediates -ProjectRoot $PSScriptRoot }
        $dotnet = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -eq $dotnet) {
            throw 'dotnet was not found. Install the x64 .NET 10 SDK and the WinUI/Windows SDK development prerequisites, then open a new PowerShell window.'
        }
        # Resolve the SDK from the repository directory, including any future global.json.
        Push-Location -LiteralPath $PSScriptRoot
        try {
            $sdkVersion = & $dotnet.Source --version
            if ($LASTEXITCODE -ne 0 -or "$sdkVersion" -notmatch '^10\.') {
                throw 'A usable .NET 10 SDK is required. Check dotnet --list-sdks and any global.json SDK pin.'
            }
            Write-Host "Building Rapid ($Configuration, win-x64)..." -ForegroundColor Cyan
            # A self-contained output includes .NET and Windows App SDK runtime files.
            # NuGet restore is performed by dotnet build; first build needs internet access.
            Invoke-RapidDotnetBuild -Dotnet $dotnet.Source -ProjectRoot $PSScriptRoot `
                -LogDirectory (Join-Path $PSScriptRoot 'artifacts\build-logs') -Arguments @(
                    'build', $project, '--configuration', $Configuration, '--runtime', 'win-x64',
                    '--self-contained', 'true', '--output', $output, '--property:Platform=x64',
                    '--property:WindowsAppSDKSelfContained=true', '--disable-build-servers')
            Invoke-RapidDotnetBuild -Dotnet $dotnet.Source -ProjectRoot $PSScriptRoot `
                -LogDirectory (Join-Path $PSScriptRoot 'artifacts\build-logs') -Arguments @(
                    'publish', (Join-Path $PSScriptRoot 'Rapid.Cli\Rapid.Cli.csproj'), '--configuration', $Configuration,
                    '--runtime', 'win-x64', '--self-contained', 'true', '--output', (Join-Path $output 'cli'),
                    '-p:Platform=x64', '-p:PublishTrimmed=false', '--disable-build-servers')
        }
        finally { Pop-Location }
    }

    if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
        throw "No runnable build exists at '$executable'. Run this script without -NoBuild first."
    }
    Write-Host 'Starting Rapid...' -ForegroundColor Green
    Start-Process -FilePath $executable -WorkingDirectory $output | Out-Null
    Write-Host 'Launch requested. If Rapid is already running, check its window or system tray.'
}
catch {
    Write-Error -Message $_.Exception.Message -ErrorAction Continue
    exit 1
}
