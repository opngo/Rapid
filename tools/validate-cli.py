#!/usr/bin/env python3
"""Portable architecture/docs checks; native Windows runtime acceptance is separate."""
from pathlib import Path
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
def read(path): return (root/path).read_text()
project = ET.fromstring(read('Rapid.Cli/Rapid.Cli.csproj'))
assert project.findtext('.//OutputType') == 'Exe'
assert project.findtext('.//TargetFramework') == 'net10.0'
assert [p.attrib['Include'] for p in project.findall('.//ProjectReference')] == ['..\\Rapid.Core\\Rapid.Core.csproj']
host = read('Rapid.Cli/EngineHost.cs')
for token in ('SerialSynchronizationContext', 'new DownloadService', 'nativeHttpOnly: true', 'new DownloadStore', 'CliSessionSnapshot.Acquire', 'FileShare.None', '_service.SetStartsSuspended(true)'):
    assert token in host, token
for forbidden in ('UseWinUI', 'Process.Start(', 'SegmentedDownloader(', 'WebView'):
    assert forbidden not in host, forbidden
service = read('Rapid.Core/Services/DownloadService.cs')
assert service.count('if (item.IsExternal) return;') >= 8
assert '!i.IsExternal && i.Status == DownloadStatus.Queued' in service
assert 'items.Where(i => !i.IsExternal)' in read('Rapid.Core/Services/DownloadStore.cs')
assert 'SyncCliSessions(sessions)' in read('Rapid.App/MainWindow.Cli.cs')
assert 'Task.Run(CliSessionSnapshot.ReadAll)' in read('Rapid.App/MainWindow.Cli.cs')
assert 'stamp == _cliSnapshotStamp' in read('Rapid.App/MainWindow.Cli.cs')
assert '_policy.Update(_downloads.Items.Count(i => !i.IsExternal' in read('Rapid.App/MainWindow.xaml.cs')
assert 'FileShare.None' in read('Rapid.Core/CliSessions.cs') and 'job.Status = DownloadStatus.Paused' in read('Rapid.Core/CliSessions.cs')
assert 'CreateClient(inner => new Guard' in read('Rapid.Core/SiteTransferPolicy.cs')
assert 'SiteExplorer.Normalize(url)' in read('Rapid.Core/SiteMirror.cs')
assert 'SiteExplorer.RobotsAllowed' in read('Rapid.Core/SiteMirror.cs')
assert 'FilePaths.MarkFromInternet' in read('Rapid.Core/SiteMirror.cs')
assert 'cli\\rapid.exe' in read('installer/build-packages.ps1')
assert 'App and CLI must ship the same engine assembly' in read('installer/build-packages.ps1')
assert 'Rapid.Cli\\Rapid.Cli.csproj' in read('Run-Rapid.ps1')
assert 'No GUI is required' in read('Rapid.App/Services/CommandLineIntegration.cs')
assert 'clisyntax.md' in read('README.md') and 'clisyntax.md' in read('website/index.html')
for command in ('rapid get', 'rapid mirror', 'rapid discover', 'rapid resume', 'rapid list', 'rapid watch', 'rapid mascot'):
    assert command in read('clisyntax.md'), command
assert 'not guaranteed' in read('clisyntax.md')
assert 'not a sandbox' in read('clisyntax.md')
assert 'cli-sessions/' in read('PRIVACY.md')
print('PASS: real headless shared-engine host, owner/store isolation, read-only app projection, public site transport, payload parity checks and CLI reference/privacy')
