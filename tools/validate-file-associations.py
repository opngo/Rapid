#!/usr/bin/env python3
"""Installer/Explorer integration contracts; does not claim Windows registry acceptance."""
from pathlib import Path
from PIL import Image
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
ui=ET.parse(r/'Rapid.Setup/MainWindow.xaml')
ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
checks={e.get(ns+'Name'):e for e in ui.iter() if e.tag.endswith('CheckBox')}
for key in ('TorrentAssociation','MagnetAssociation','MagnetProtocolAssociation'):
 assert checks[key].get('IsChecked')=='False'
n=(r/'installer/file-associations.nsh').read_text()
assert 'UserChoice' not in '\n'.join(line for line in n.splitlines() if not line.strip().startswith(';'))
assert 'HKLM' not in n and 'OpenWithProgids' in n and 'HKCR' in n
for text in ('Rapid.Torrent','Rapid.MagnetFile','Rapid.MagnetLink','DefaultIcon','rapid-file.ico','RegisteredApplications','SHChangeNotify','un.RemoveFileAssociations'):
 assert text in n,text
assert '"$INSTDIR' in n
main=(r/'installer/rapid.nsi').read_text()
assert 'Call RegisterFileAssociations' in main and 'Call un.RemoveFileAssociations' in main
project=(r/'Rapid.App/Rapid.App.csproj').read_text()
assert 'Assets\\FileTypes\\rapid-file.ico' in project
icon=Image.open(r/'Rapid.App/Assets/FileTypes/rapid-file.ico')
assert {(16,16),(32,32),(48,48),(256,256)} <= icon.ico.sizes()
activation=(r/'Rapid.App/MainWindow.FileAssociations.cs').read_text()
assert 'ConfirmTorrentAsync' in activation and 'MagnetLink.Parse(address)' in activation
assert 'file.Length > 65536' in activation and 'ShowInWindowAsync' in activation
program=(r/'Rapid.App/Program.cs').read_text()
assert 'FileOpenRelay.Send(files)' in program and 'FileOpenRelay.ListenAsync' in program
print('PASS: opt-in associations, per-user/default-safe registry policy, owned uninstall cleanup, multi-size supplied file icon, bounded magnet file parsing, confirmation and running-instance relay wiring')
