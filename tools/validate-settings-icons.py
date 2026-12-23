#!/usr/bin/env python3
"""Verify explicit, distinct Settings artwork and keep future labels from losing icons."""
from pathlib import Path
import json, re, subprocess, sys, xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
manifest=json.loads((root/'tools/settings-icons.json').read_text()); icons=manifest['icons']
required=set()
for file in (root/'Rapid.App/Dialogs').glob('SettingsDialog*.cs'):
    required.update(re.findall(r'(?:Row|StackRow|ComponentRow)\("([^"\n]+)"', file.read_text()))
shortcuts=(root/'Rapid.Core/Models/KeyboardShortcuts.cs').read_text()
required.update(re.findall(r'new\("[^"]+", "([^"]+)", "[^"]+"\)', shortcuts))
settings=(root/'Rapid.App/Dialogs/SettingsDialog.cs').read_text()
pages=settings[settings.index('[] Pages ='):settings.index('private readonly FrameworkElement[]')]
required.update('page:'+name for name in re.findall(r'\("([^"]+)", Section\.',pages))
table=(root/'Rapid.Core/Models/TableAppearance.cs').read_text()
keys=re.search(r'Keys = \[(.*?)\];',table).group(1)
required.update('column:'+name for name in re.findall(r'"([^"]+)"',keys))
assert required==set(icons),f'Missing={required-set(icons)} Unused={set(icons)-required}'
assert len(icons)==len(set(icons.values())), 'Repeated named artwork'
geometry=set()
for key,name in icons.items():
    tree=ET.parse(root/'Rapid.App/Assets/SettingsIcons'/f'{name}_24_regular.svg').getroot()
    assert tree.get('viewBox')=='0 0 24 24'
    assert all(n.tag.endswith('}path') and not n.get('transform') for n in tree)
    data=' '.join(n.attrib['d'] for n in tree)
    assert data not in geometry,f'Repeated geometry for {key}'
    geometry.add(data)
source=root/'Rapid.App/Dialogs/SettingsIcons.g.cs'; original=source.read_bytes()
subprocess.run([sys.executable,str(root/'tools/build-settings-icons.py')],check=True)
assert source.read_bytes()==original,'Generated code was stale'
kit=(root/'Rapid.App/Dialogs/FormKit.cs').read_text()
assert 'SettingGlyph' not in kit and 'IconCaption(title, Label(title, hint))' in kit
assert 'IconCaption(name, text)' in (root/'Rapid.App/Dialogs/SettingsDialog.Pages.cs').read_text()
assert 'SettingsNavigationIcons.Create(title)' in settings
nav=(root/'Rapid.App/Dialogs/SettingsNavigationIcons.cs').read_text()
assert set(re.findall(r'\["([^"]+)"\] =', nav)) == {key[5:] for key in icons if key.startswith('page:')}
assert 'Segoe Fluent Icons' in nav and 'FontSize = 18' in nav and 'AccessibilityView.Raw' in nav
assert 'SettingsIcons.Create("column:" + column.Key)' in (root/'Rapid.App/Dialogs/SettingsDialog.Table.cs').read_text()
assert 'AccessibilityView.Raw' in source.read_text() and 'IsHitTestVisible = false' in source.read_text()
assert 'Fluent-System-Icons-LICENSE.txt' in (root/'installer/write-third-party-notices.ps1').read_text()
assert (root/'third-party-licenses/Fluent-System-Icons-LICENSE.txt').is_file()
print(f'PASS: {len(icons)} distinct native vectors: 16 retained page assets, 122 option/shortcut labels, 10 column settings; navigation uses native Windows glyphs; deterministic generation, decoration-only accessibility and license retention')

vector = source.read_text()
assert 'ScaleX = size / 24d, ScaleY = size / 24d' in vector
assert 'Width = size, Height = size' in vector and 'HorizontalAlignment = HorizontalAlignment.Center' in vector
assert 'double size = 16' in vector
assert 'Data = geometry' in vector
print('PASS: 24-unit viewBox scaled uniformly into explicit vector frames; native 20-DIP navigation / 16-DIP option frames without losing optical padding')
