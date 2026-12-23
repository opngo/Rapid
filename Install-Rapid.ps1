#requires -Version 5.1
<#
.SYNOPSIS
Runs an existing Rapid NSIS Setup EXE. No MSIX or certificate import is required.
.EXAMPLE
.\Install-Rapid.ps1 -PackagePath .\artifacts\1.6.9.0\Rapid-1.6.9.0-win-x64-setup.unsigned.exe
.EXAMPLE
.\Install-Rapid.ps1 -PackagePath .\Rapid-setup.exe -Silent
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param([Parameter(Mandatory)][string]$PackagePath, [switch]$Silent)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
try {
    if ($env:OS -ne 'Windows_NT') { throw 'Setup installation requires Windows.' }
    $file = Get-Item -LiteralPath $PackagePath -ErrorAction Stop
    if ($file.PSIsContainer -or $file.Extension -ine '.exe') { throw 'Select the Rapid Setup .exe produced by Build-Installer.ps1, not an MSIX or the application executable.' }
    $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
    if ($signature.Status -eq 'HashMismatch') { throw 'The installer signature is invalid: the file has changed. Do not run it.' }
    if ($signature.Status -ne 'Valid') { Write-Warning "Installer signature status: $($signature.Status). Only run a Setup EXE you built or obtained from a trusted source. Windows execution policy and SmartScreen are not bypassed." }
    if ($PSCmdlet.ShouldProcess($file.FullName, 'Run Rapid Setup')) {
        $arguments = @{ FilePath = $file.FullName; Wait = $true; PassThru = $true }
        if ($Silent) { $arguments.ArgumentList = '/S' }
        $result = Start-Process @arguments
        if ($result.ExitCode -ne 0) { throw "Setup exited with code $($result.ExitCode). It may have failed or been cancelled." }
        Write-Host 'Rapid Setup completed. Open Rapid from Start.' -ForegroundColor Green
    }
} catch { Write-Error -Message $_.Exception.Message -ErrorAction Continue; exit 1 }
