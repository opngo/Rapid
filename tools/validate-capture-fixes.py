#!/usr/bin/env python3
"""Supplement executable browser/engine tests with WinUI capture wiring contracts."""
from pathlib import Path
r = Path(__file__).resolve().parents[1]
metadata = (r/'Rapid.App/Dialogs/NewDownloadDialog.Metadata.cs').read_text()
assert metadata.index('if (Address == _browserCaptureAddress) return;') < metadata.index('HttpMethod.Head')
dialog = (r/'Rapid.App/Dialogs/NewDownloadDialog.xaml.cs').read_text()
assert dialog.index('_browserCaptureAddress = url.Trim();') < dialog.index('AddressBox.Text = url;')
handoff = (r/'Rapid.App/MainWindow.Handoff.cs').read_text()
assert 'CaptureContext.ForAddress(request, dialog.Address)' in handoff
assert 'ConfirmNotDuplicateAsync(edited.Url,' in handoff
assert 'AddFromCapture(edited, options.StartNow, options)' in handoff
assert 'ProxyProtocolOverride = chosen?.ProxyProtocolOverride' in handoff
service = (r/'Rapid.Core/Services/DownloadService.cs').read_text()
assert 'ResumeExisting = item.FilePath is not null' in service
assert '!Items.Any(other => other != item' in service
capture = (r/'extensions/chromium/capture-chromium.js').read_text()
assert 'const downloadRequestHeaders = new Map();' in capture
assert 'downloadRequestHeaders.delete(url);' in capture
assert 'referrer: item.referrer || null' in capture
# Header credentials must not get added to the session-persisted method history.
assert 'history.push({ url: details.url, method: details.method, time: details.timeStamp });' in capture
print('PASS: browser metadata is not re-probed without credentials; URL edits and proxy protocol honored; fresh items do not own partials; real referrer and in-memory header capture wired')
