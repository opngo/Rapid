"""Portable tray/release regression checks; native Windows acceptance is separate."""
from pathlib import Path
import json
import re
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
def read(name): return (root / name).read_text()
tray = read('Rapid.App/Interop/TrayIcon.cs')
menu = read('Rapid.App/Interop/TrayMenuWindow.cs')
commands = read('Rapid.App/MainWindow.Tray.cs')
for token in ('new TrayMenuWindow()', 'ShowLegacyMenu()', '_modernMenu?.Dispose()', 'Func<bool>? IsChecked', 'MenuTheme'):
    assert token in tray, token
for token in ('new MenuFlyout()', 'new DesktopAcrylicBackdrop()', 'DesktopAcrylicController.IsSupported()', 'HighContrast', 'IsShownInSwitchers = false', 'GetCursorPos', 'FlyoutPlacementMode.Auto', 'new ToggleMenuFlyoutItem', 'entry.IsChecked()', 'MenuFlyoutSubItem', 'GetOpenPopupsForXamlRoot', 'SettingsIcons.Create(key, 16)', 'new CornerRadius(8)', '_owner.Close()', 'Failed?.Invoke()'):
    assert token in menu, token
assert 'RestoreFromTray' not in menu and 'Timer' not in menu
assert commands.count('_tray.AddMenuItem(') == 8
assert commands.count('_tray.AddSubmenu(') == 2
assert 'RootGrid.ActualTheme' in commands
keys = set(re.findall(r'\["([^"]+)"\] =', read('Rapid.App/Dialogs/SettingsIcons.g.cs')))
for key in ('page:Downloads','Add download','Open Settings','Open download folder','Resume all','Pause all','Speed limit','Continue downloads in the background','Copy diagnostics','Shut down the computer'):
    assert key in keys, key
for name in ('Rapid.App/Rapid.App.csproj','Rapid.Setup/Rapid.Setup.csproj'):
    doc = ET.fromstring(read(name))
    assert doc.findtext('.//Version') == '1.6.9', name
for name in ('Rapid.App/app.manifest','Rapid.Setup/app.manifest'):
    assert 'version="1.6.9.0"' in read(name), name
for name in ('extensions/chromium/manifest.json','extensions/firefox/manifest.json'):
    assert json.loads(read(name))['version'] == '1.6.9', name
for name in ('README.md','website/index.html','docs/badges/version.svg','installer/README.md'):
    assert '1.6.9' in read(name), name
assert '## 1.6.9' in read('CHANGELOG.md') and '## 1.6.2' in read('CHANGELOG.md')
print('PASS: tray owner, Acrylic/fallback, commands/checks/icons, disposal and 1.6.9 release metadata (structural only)')
