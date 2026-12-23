#requires -Version 7.2
<#
.SYNOPSIS
Builds a conventional Windows x64 Setup EXE for Rapid using NSIS (not MSIX).
.EXAMPLE
.\Build-Installer.ps1
.EXAMPLE
.\Build-Installer.ps1 -Install
.EXAMPLE
.\Build-Installer.ps1 -CertificateThumbprint $thumbprint
.NOTES
Requires PowerShell 7.2+, .NET 10 SDK, Windows SDK and NSIS 3 on Windows.
Signing is optional. Does not install prerequisites, elevate or change trust/policy.
#>
[CmdletBinding()]
param(
    [string]$CertificateThumbprint,
    [string]$PublisherDisplayName = 'Rapid',
    [switch]$Install,
    [switch]$Silent,
    [switch]$KeepStaging,
    [switch]$Clean
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools\Build-Diagnostics.ps1')
try {
    if (-not $IsWindows) { throw 'Build the Setup EXE on Windows using PowerShell 7.' }
    if ($Silent -and -not $Install) { throw '-Silent applies to -Install. Use both switches together.' }
    $dotnet = Get-Command dotnet -CommandType Application -ErrorAction Stop
    $nsis = Get-Command makensis.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    $nsisPath = if ($nsis) { $nsis.Source } else { Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe' }
    if (-not (Test-Path -LiteralPath $nsisPath -PathType Leaf)) {
        throw 'NSIS 3 was not found. Install NSIS (for example: winget install --id NSIS.NSIS -e), reopen PowerShell, and run this script again.'
    }
    Push-Location -LiteralPath $PSScriptRoot
    try {
        $version = & $dotnet.Source --version
        if ($LASTEXITCODE -ne 0 -or "$version" -notmatch '^10\.') { throw 'Install the .NET 10 SDK and check global.json.' }
        if ($Clean) { Clear-RapidBuildIntermediates -ProjectRoot $PSScriptRoot }
        $arguments = @{ Format = 'Exe'; PublisherDisplayName = $PublisherDisplayName; KeepStaging = $KeepStaging }
        if ($CertificateThumbprint) {
            $CertificateThumbprint = $CertificateThumbprint.Replace(' ', '')
            if ($CertificateThumbprint -notmatch '^[A-Fa-f0-9]{40}$') { throw 'Enter a 40-character signing-certificate thumbprint from CurrentUser\My.' }
            $cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$CertificateThumbprint"
            if (-not $cert.HasPrivateKey -or $cert.NotAfter -le (Get-Date) -or $cert.NotBefore -gt (Get-Date)) { throw 'The signing certificate must be valid and have a private key.' }
            $arguments.CertificateThumbprint = $CertificateThumbprint
            $arguments.Publisher = $cert.Subject
        }
        & (Join-Path $PSScriptRoot 'installer\build-packages.ps1') @arguments
        [xml]$project = Get-Content (Join-Path $PSScriptRoot 'Rapid.App\Rapid.App.csproj') -Raw
        $v = [version][string]$project.Project.PropertyGroup.Version
        $packageVersion = '{0}.{1}.{2}.{3}' -f $v.Major, $v.Minor, [Math]::Max(0, $v.Build), [Math]::Max(0, $v.Revision)
        $directory = Join-Path $PSScriptRoot "artifacts\$packageVersion"
        $suffix = if ($CertificateThumbprint) { '' } else { '.unsigned' }
        $setup = Join-Path $directory "Rapid-$packageVersion-win-x64-setup$suffix.exe"
        if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Packaging did not produce the expected Setup EXE.' }
        Write-Host "Setup EXE: $setup" -ForegroundColor Cyan
        if (-not $CertificateThumbprint) { Write-Warning 'This Setup EXE is unsigned. Windows may display a publisher/SmartScreen warning. No certificate import is required; organization policy can still block execution.' }
        if ($Install) {
            $launch = @{ FilePath = $setup; Wait = $true; PassThru = $true }
            if ($Silent) { $launch.ArgumentList = '/S' }
            $result = Start-Process @launch
            if ($result.ExitCode -ne 0) { throw "Setup exited with code $($result.ExitCode); installation may have failed or been cancelled." }
            Write-Host 'Setup completed. Open Rapid from Start.' -ForegroundColor Green
        }
    } finally { Pop-Location }
} catch { Write-Error -Message $_.Exception.Message -ErrorAction Continue; exit 1 }
