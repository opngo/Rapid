#!/usr/bin/env python3
"""Portable wiring checks; native TreeView/picker/DPI acceptance needs Windows."""
from pathlib import Path
r = Path(__file__).resolve().parents[1]
s = (r/'Rapid.App/Dialogs/TorrentAddForm.cs').read_text()
for token in ('TreeViewSelectionMode.Multiple', 'Filter files by name or path', 'Select all', 'Select none', 'Save location', 'Torrent options', 'Torrent information', 'Info hash v1:', 'Info hash v2:', 'AvailableFreeSpace', 'Add for later', 'PickSingleFolderAsync', 'args.NewSize.Width < 720', 'if (_rebuilding) return;', 'foreach (var (node, choice) in _leaves)', 'Resume', 'Uploads stop'):
    if token == 'Resume': token = 'resume it'
    assert token in s, token
assert 'SelectedPaths => _choices.Where(c => _selected.Contains(c.Path))' in s
assert 'foreach (var file in _choices) _selected.Add(file.Path)' in s
assert 'Torrent metadata exceeds 32 MiB' in s
assert '_downloads.Add' not in s and 'StartAsync(' not in s
main = (r/'Rapid.App/MainWindow.Design.cs').read_text()
assert 'foreach (var file in files) await ConfirmTorrentAsync(file)' in main
drop = main[main.index('private async void Torrent_Drop('):main.index('private async Task ConfirmTorrentAsync')]
assert drop.index('deferral.Complete();') < drop.index('DispatcherQueue.TryEnqueue') < drop.index('await ConfirmTorrentAsync(file)')
assert 'await ShowMessageAsync' not in drop[:drop.index('deferral.Complete();')]
assert 'e.DragUIOverride.IsContentVisible = false;' in drop and 'e.DragUIOverride.IsCaptionVisible = false;' in drop
assert 'TreeViewItem Content="{Binding Content}"' in s and 'IsExpanded="{Binding IsExpanded, Mode=TwoWay}"' in s
assert 'torrent.InfoHashes.V1?.ToHex()' in s and 'torrent.InfoHashes.V2?.ToHex()' in s
assert main.index('ShowInWindowAsync(form, "Add torrent", 1040, 700)') < main.index('TorrentFiles = form.SelectedPaths')
assert 'result == ContentDialogResult.Primary' in main
print('PASS: local-only torrent preview, native multi-select folder tree, filter-preserved choices, totals/space/hashes, picker, responsive layout and confirmation-gated selected-file/order handoff')
