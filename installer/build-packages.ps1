#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidateSet('Both', 'Exe', 'Msix')][string]$Format = 'Exe',
    [string]$Publisher = 'CN=Rapid Development',
    [string]$PublisherDisplayName = 'Rapid',
    [ValidatePattern('^[A-Za-z0-9.-]{3,50}$')][string]$IdentityName = 'Rapid.DownloadManager',
    [string]$CertificateThumbprint,
    [switch]$KeepStaging,
    [switch]$DevelopmentSigning,
    [uri]$TimestampUrl = 'http://timestamp.digicert.com'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$projectRoot = Split-Path $PSScriptRoot -Parent
. (Join-Path $projectRoot 'tools\Build-Diagnostics.ps1')
[xml]$project = Get-Content (Join-Path $projectRoot 'Rapid.App\Rapid.App.csproj') -Raw
$version = [version][string]$project.Project.PropertyGroup.Version
$packageVersion = '{0}.{1}.{2}.{3}' -f $version.Major, $version.Minor, [Math]::Max(0, $version.Build), [Math]::Max(0, $version.Revision)
$artifactRoot = Join-Path $projectRoot "artifacts\$packageVersion"
# Fresh staging on every run; no recursive cleanup of a caller-supplied path.
$stagingRoot = Join-Path $artifactRoot ('staging-' + [guid]::NewGuid().ToString('N'))
$payload = Join-Path $stagingRoot 'payload'
New-Item -ItemType Directory -Path $payload -Force | Out-Null

function Invoke-Checked([string]$Executable, [string[]]$Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Executable exited with code $LASTEXITCODE" }
}

function Find-SdkTool([string]$Name) {
    $command = Get-Command $Name -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $nugetRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' }
    $candidates = @(@(
        Get-ChildItem (Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin\*\x64\$Name") -ErrorAction SilentlyContinue
        Get-ChildItem (Join-Path $nugetRoot "microsoft.windows.sdk.buildtools\*\bin\*\x64\$Name") -ErrorAction SilentlyContinue
    ) | Sort-Object FullName -Descending)
    if ($candidates.Count -eq 0) { throw "$Name not found. Restore/build the app to obtain Microsoft.Windows.SDK.BuildTools, or install Windows SDK tools." }
    return $candidates[0].FullName
}

Invoke-RapidDotnetBuild -Dotnet 'dotnet' -ProjectRoot $projectRoot -LogDirectory (Join-Path $projectRoot 'artifacts\build-logs') -Arguments @('publish', (Join-Path $projectRoot 'Rapid.App\Rapid.App.csproj'),
    '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-p:Platform=x64',
    '-p:WindowsAppSDKSelfContained=true', '-p:PublishSingleFile=false', '-p:PublishTrimmed=false',
    '-p:DebugType=None', '-p:DebugSymbols=false',
    '--disable-build-servers', '-o', $payload)

# Separate output/runtime avoids overwriting the GUI host's runtimeconfig or dependencies.
Invoke-RapidDotnetBuild -Dotnet 'dotnet' -ProjectRoot $projectRoot -LogDirectory (Join-Path $projectRoot 'artifacts\build-logs') -Arguments @('publish', (Join-Path $projectRoot 'Rapid.Cli\Rapid.Cli.csproj'),
    '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-p:Platform=x64',
    '-p:PublishSingleFile=false', '-p:PublishTrimmed=false', '-p:DebugType=None', '-p:DebugSymbols=false',
    '--disable-build-servers', '-o', (Join-Path $payload 'cli'))
if (!(Test-Path (Join-Path $payload 'cli\rapid.exe')) -or !(Test-Path (Join-Path $payload 'cli\clisyntax.md'))) { throw 'Incomplete headless CLI payload.' }
if ((Get-FileHash (Join-Path $payload 'Rapid.Core.dll')).Hash -ne (Get-FileHash (Join-Path $payload 'cli\Rapid.Core.dll')).Hash) { throw 'App and CLI must ship the same engine assembly.' }

foreach ($required in @('Rapid.App.exe', 'coreclr.dll', 'hostfxr.dll', 'Microsoft.UI.Xaml.dll', 'Assets\rapid.ico', 'Assets\FileTypes\rapid-file.ico',
    'App.xbf', 'MainWindow.xbf', 'Rapid.App.pri', 'Assets\Icons.xbf', 'Assets\Density.xbf', 'Themes\DesignSystem.xbf', 'Themes\Generic.xbf', 'Dialogs\NewDownloadDialog.xbf')) {
    if (!(Test-Path (Join-Path $payload $required))) { throw "Incomplete self-contained payload: $required is absent." }
}

# Assemble extensions explicitly so publish does not depend on build-output copy behavior.
$extensionRoot = Join-Path $payload 'extensions'
$chromium = Join-Path $extensionRoot 'chromium'
$firefox = Join-Path $extensionRoot 'firefox'
New-Item -ItemType Directory -Path $chromium, $firefox -Force | Out-Null
Copy-Item (Join-Path $projectRoot 'extensions\chromium\*') $chromium -Recurse -Force
foreach ($pattern in @('common.js', 'media.js', 'video-overlay.js', 'popup.*', 'options.*', 'icon*.png')) {
    Copy-Item (Join-Path $chromium $pattern) $firefox -Force
}
Copy-Item (Join-Path $projectRoot 'extensions\firefox\*') $firefox -Force
$xpi = Join-Path $extensionRoot 'rapid-firefox.xpi'
if (Test-Path $xpi) { Remove-Item -LiteralPath $xpi }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($firefox, $xpi)
Copy-Item (Join-Path $projectRoot 'LICENSE') $payload
Copy-Item (Join-Path $projectRoot 'NOTICE') $payload
Copy-Item (Join-Path $projectRoot 'PRIVACY.md') $payload
New-Item -ItemType Directory -Path (Join-Path $payload 'docs') -Force | Out-Null
Copy-Item (Join-Path $projectRoot 'README.md') $payload
Copy-Item (Join-Path $projectRoot 'CHANGELOG.md') $payload
Copy-Item (Join-Path $projectRoot 'clisyntax.md') $payload
& (Join-Path $PSScriptRoot 'write-third-party-notices.ps1') -PayloadPath $payload
& (Join-Path $PSScriptRoot 'write-engine-manifest.ps1') -PayloadPath $payload

$signTool = $null
if ($CertificateThumbprint) {
    $CertificateThumbprint = $CertificateThumbprint.Replace(' ', '')
    $certificate = Get-Item "Cert:\CurrentUser\My\$CertificateThumbprint"
    if ($certificate.Subject -cne $Publisher) { throw 'Certificate subject must exactly match Publisher.' }
    if (!$certificate.HasPrivateKey) { throw 'Signing certificate has no private key.' }
    $signTool = Find-SdkTool 'signtool.exe'
}
function Sign-Artifact([string]$Path) {
    if ($signTool) {
        Invoke-Checked $signTool @('sign', '/sha1', $CertificateThumbprint, '/fd', 'SHA256', '/tr', $TimestampUrl.AbsoluteUri, '/td', 'SHA256', $Path)
        if ($DevelopmentSigning) {
            Write-Warning 'Development artifact signed; publisher-chain verification is deferred until the certificate is explicitly trusted. Windows still enforces trust at installation.'
        } else { Invoke-Checked $signTool @('verify', '/pa', $Path) }
    }
}

$suffix = if ($signTool) { '' } else { '.unsigned' }
$outputs = [System.Collections.Generic.List[string]]::new()
if ($Format -in @('Both', 'Exe')) {
    $nsis = Get-Command makensis.exe -ErrorAction SilentlyContinue
    $nsisPath = if ($nsis) { $nsis.Source } else { Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe' }
    if (!(Test-Path $nsisPath)) { throw 'NSIS was not found. Install NSIS or put makensis.exe on PATH.' }
    $setupProject = Join-Path $projectRoot 'Rapid.Setup\Rapid.Setup.csproj'
    $setupCommon = @('-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
        '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:PublishTrimmed=false',
        "-p:Version=$version", '--disable-build-servers')
    # Publish the light maintenance host first, without the engine embedded. This
    # prevents a circular payload: it uses installed Maintenance.exe for repairs.
    $maintenanceHost = Join-Path $stagingRoot 'maintenance-host'
    Invoke-RapidDotnetBuild -Dotnet 'dotnet' -ProjectRoot $projectRoot -LogDirectory (Join-Path $projectRoot 'artifacts\build-logs') `
        -Arguments (@('publish', $setupProject) + $setupCommon + @('-p:RapidSetupEngine=', '-o', $maintenanceHost))
    $maintenanceExe = Join-Path $maintenanceHost 'rapid-setup.exe'
    if (!(Test-Path -LiteralPath $maintenanceExe)) { throw 'Modern maintenance host was not produced.' }
    Sign-Artifact $maintenanceExe
    Copy-Item -LiteralPath $maintenanceExe -Destination (Join-Path $payload 'Setup.exe') -Force
    $setupRuntimeConfig = Join-Path $projectRoot 'Rapid.Setup\bin\Release\net10.0-windows\win-x64\rapid-setup.runtimeconfig.json'
    & (Join-Path $PSScriptRoot 'write-third-party-notices.ps1') -PayloadPath $payload -SetupRuntimeConfigPath $setupRuntimeConfig
    $enginePath = Join-Path $stagingRoot 'rapid-engine.exe'
    Invoke-Checked $nsisPath @('/V2', '/DRAPID_MODERN=1', "/DRAPID_VERSION=$packageVersion", "/DRAPID_PAYLOAD=$payload",
        "/DRAPID_OUTPUT=$enginePath", "/DRAPID_PUBLISHER=$PublisherDisplayName", (Join-Path $PSScriptRoot 'rapid.nsi'))
    Sign-Artifact $enginePath
    # The deliverable is the WPF front end. NSIS is its private silent engine,
    # not the user-facing wizard. Single-file self-contained output needs no .NET install.
    $modernHost = Join-Path $stagingRoot 'modern-host'
    Invoke-RapidDotnetBuild -Dotnet 'dotnet' -ProjectRoot $projectRoot -LogDirectory (Join-Path $projectRoot 'artifacts\build-logs') `
        -Arguments (@('publish', $setupProject) + $setupCommon + @("-p:RapidSetupEngine=$enginePath", '-o', $modernHost))
    $exePath = Join-Path $artifactRoot "Rapid-$packageVersion-win-x64-setup$suffix.exe"
    Copy-Item -LiteralPath (Join-Path $modernHost 'rapid-setup.exe') -Destination $exePath -Force
    Sign-Artifact $exePath
    $outputs.Add($exePath)
}

if ($Format -in @('Both', 'Msix')) {
    $makeAppx = Find-SdkTool 'makeappx.exe'
    $msixStage = Join-Path $stagingRoot 'msix'
    Copy-Item -LiteralPath $payload -Destination $msixStage -Recurse
    # The modern per-user EXE maintenance host is not an MSIX maintenance tool.
    $msixSetup = Join-Path $msixStage 'Setup.exe'
    if (Test-Path -LiteralPath $msixSetup) { Remove-Item -LiteralPath $msixSetup -Force }
    $assets = Join-Path $msixStage 'PackageAssets' 
    New-Item -ItemType Directory -Path $assets | Out-Null
    Add-Type -AssemblyName System.Drawing
    $source = [System.Drawing.Image]::FromFile((Join-Path $payload 'Assets\rapid-icon.png'))
    try {
        foreach ($asset in @(@('StoreLogo', 50), @('Square44x44Logo', 44), @('Square150x150Logo', 150))) {
            $bitmap = [System.Drawing.Bitmap]::new([int]$asset[1], [int]$asset[1])
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.DrawImage($source, 0, 0, [int]$asset[1], [int]$asset[1])
                $bitmap.Save((Join-Path $assets ($asset[0] + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
            } finally { $graphics.Dispose(); $bitmap.Dispose() }
        }
    } finally { $source.Dispose() }
    $manifest = Get-Content (Join-Path $PSScriptRoot 'AppxManifest.xml') -Raw
    $manifest = $manifest.Replace('@IDENTITY@', [System.Security.SecurityElement]::Escape($IdentityName)).
        Replace('@PUBLISHER@', [System.Security.SecurityElement]::Escape($Publisher)).
        Replace('@PUBLISHER_DISPLAY@', [System.Security.SecurityElement]::Escape($PublisherDisplayName)).
        Replace('@VERSION@', $packageVersion)
    Set-Content -LiteralPath (Join-Path $msixStage 'AppxManifest.xml') -Value $manifest -Encoding utf8
    # Packaged resource lookup loads resources.pri, while the EXE uses Rapid.App.pri.
    # Re-index the already merged app/WinUI resources under the package identity.
    # Indexing every loose PRI again creates conflicting theme entries instead.
    $makePri = Find-SdkTool 'makepri.exe'
    $priInput = Join-Path $stagingRoot 'pri-input'
    New-Item -ItemType Directory -Path $priInput | Out-Null
    Copy-Item -LiteralPath (Join-Path $payload 'Rapid.App.pri') -Destination $priInput
    $priConfig = Join-Path $stagingRoot 'priconfig.xml'
    Set-Content -LiteralPath $priConfig -Encoding utf8 -Value '<resources targetOsVersion="10.0.0" majorVersion="1"><index root="\" startIndexAt="\"><indexer-config type="folder" foldernameAsQualifier="true" filenameAsQualifier="true" qualifierDelimiter="." /><indexer-config type="PRI" /></index></resources>'
    $resources = Join-Path $msixStage 'resources.pri'
    Invoke-Checked $makePri @('new', '/pr', $priInput, '/cf', $priConfig, '/in', $IdentityName,
        '/mn', (Join-Path $msixStage 'AppxManifest.xml'), '/of', $resources, '/o')
    $priDump = Join-Path $stagingRoot 'resources.xml'
    Invoke-Checked $makePri @('dump', '/if', $resources, '/of', $priDump, '/o')
    $resourceText = Get-Content -LiteralPath $priDump -Raw
    if ($resourceText -notmatch 'themeresources\.(xaml|xbf)' -or $resourceText -notmatch 'MainWindow\.xbf') {
        throw 'The MSIX resource index is missing WinUI themes or the app window.'
    }
    $msixPath = Join-Path $artifactRoot "Rapid-$packageVersion-win-x64$suffix.msix"
    Invoke-Checked $makeAppx @('pack', '/d', $msixStage, '/p', $msixPath, '/o')
    Sign-Artifact $msixPath
    $outputs.Add($msixPath)
}

$checksums = foreach ($path in $outputs) {
    $hash = Get-FileHash -LiteralPath $path -Algorithm SHA256
    '{0}  {1}' -f $hash.Hash.ToLowerInvariant(), (Split-Path $path -Leaf)
}
$checksums | Set-Content -LiteralPath (Join-Path $artifactRoot 'SHA256SUMS.txt') -Encoding ascii
if (!$KeepStaging) {
    $resolvedArtifactRoot = (Resolve-Path -LiteralPath $artifactRoot).Path
    $resolvedStagingRoot = (Resolve-Path -LiteralPath $stagingRoot).Path
    if ([IO.Path]::GetDirectoryName($resolvedStagingRoot) -ne $resolvedArtifactRoot -or
        [IO.Path]::GetFileName($resolvedStagingRoot) -notmatch '^staging-[0-9a-f]{32}$') {
        throw 'Refusing to clean a staging path outside this artifact directory.'
    }
    Remove-Item -LiteralPath $resolvedStagingRoot -Recurse -Force
}
$outputs | ForEach-Object { Write-Host "Built: $_" }
if (!$signTool) {
    if ($Format -in @('Both', 'Msix')) { Write-Warning 'Unsigned MSIX requires trusted signing before normal installation.' }
    if ($Format -in @('Both', 'Exe')) { Write-Warning 'Setup EXE built without code signing. It requires no MSIX certificate import, but Windows reputation or organization policy may warn or block it.' }
}
