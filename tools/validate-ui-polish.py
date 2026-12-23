#!/usr/bin/env python3
"""Portable UI regressions. Does not replace native Windows interaction/DPI checks."""
from pathlib import Path
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
def read(name): return (root/name).read_text()
xaml = read('Rapid.App/MainWindow.xaml')
ET.fromstring(xaml)
assert 'CanDragItems="False" CanReorderItems="False"' in xaml
assert 'CanDrag="True" DragStarting="CompletedRow_DragStarting"' in xaml
assert 'DragItemsStarting=' not in xaml
source = read('Rapid.App/MainWindow.FileDrag.cs')
assert 'new SoftwareBitmap(BitmapPixelFormat.Bgra8, 1, 1, BitmapAlphaMode.Premultiplied)' in source
assert 'CopyFromBuffer(new byte[4].AsBuffer())' in source
assert 'e.DragUI.SetContentFromSoftwareBitmap' in source
assert 'new BitmapImage' not in source and 'SetContentFromBitmapImage' not in source
assert 'FileDragPolicy.GetPaths' in source and '_rightGestureActive' in source
assert 'DataPackageOperation.Copy | DataPackageOperation.Move' in source
assert 'File.Move(' not in source and 'File.Delete(' not in source
assert 'new CornerRadius(6)' in read('Rapid.App/MainWindow.Columns.cs')
assert 'form is MessageWindowForm ? 6 : 4' in read('Rapid.App/Dialogs/UtilityWindow.cs')
settings = read('Rapid.Core/Services/AppSettings.cs')
assert 'SelectionHighlight.DefaultOpacity' in settings and 'SettingsVersion < 9' in settings
assert 'highContrast ? 1d' in read('Rapid.App/MainWindow.Design.cs')
colors = read('Rapid.App/Dialogs/SettingsDialog.Colors.cs')
for token in ('new ColorPicker', 'IsAlphaEnabled = false', 'IsHexInputVisible = true', 'Use color', 'Cancel', 'System', 'AutomationProperties.SetName'):
    assert token in colors, token
assert '_settings.' not in colors, 'picker must only edit a draft textbox'
assert read('Rapid.App/Dialogs/SettingsDialog.Table.cs').count('ColorEditor(') == 2
visuals = read('Rapid.App/Dialogs/SettingsDialog.TransferVisuals.cs')
assert visuals.count('Color("') == 6
assert 'Slider _selectionStrength' in visuals and 'Minimum = 0, Maximum = 80' in visuals
assert 'strengthLabel.Text' in visuals
print('PASS: rounded column/confirmation controls, badge-only non-lifting row drag, subtle migrated selection slider, all eight native color-picker drafts and high-contrast override')
