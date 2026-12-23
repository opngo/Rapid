param(
    [ValidateSet('list','add','pause','resume','hide','unhide','remove')][string]$Command = 'list',
    [string]$Value,
    [string]$DataDirectory = "$env:LOCALAPPDATA\Rapid"
)
# Legacy GUI-control adapter only. New headless CLI: Rapid.Cli (rapid.exe). See clisyntax.md.
$ErrorActionPreference = 'Stop'
# Same-user local file IPC, not an unauthenticated HTTP management port.
$directory = Join-Path $DataDirectory 'commands'
New-Item -ItemType Directory -Force $directory | Out-Null
$key = [guid]::NewGuid().ToString('N')
$request = Join-Path $directory "$key.request.json"
$response = Join-Path $directory "$key.response.json"
$temporary = "$request.tmp"
try {
    @{ Command = $Command; Id = $(if ($Command -ne 'add') { $Value }); Url = $(if ($Command -eq 'add') { $Value }) } |
        ConvertTo-Json | Set-Content -LiteralPath $temporary -Encoding UTF8
    Move-Item -LiteralPath $temporary -Destination $request
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    while (!(Test-Path -LiteralPath $response)) {
        if ([DateTime]::UtcNow -gt $deadline) { throw 'Rapid did not respond. Start Rapid, or use -DataDirectory for portable/custom storage.' }
        Start-Sleep -Milliseconds 150
    }
    $result = Get-Content -LiteralPath $response -Raw | ConvertFrom-Json
    if (!$result.Ok) { throw $result.Error }
    if ($null -ne $result.Data) { $result.Data | ConvertTo-Json -Depth 6 } else { 'OK' }
} finally {
    Remove-Item -LiteralPath $request,$response,$temporary -Force -ErrorAction SilentlyContinue
}
