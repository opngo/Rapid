#!/usr/bin/env python3
"""Installer style contracts and computed palette contrast; native Windows review is separate."""
from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
u='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'
x='{http://schemas.microsoft.com/winfx/2006/xaml}'
theme=ET.parse(r/'Rapid.Setup/App.xaml').getroot()
brush={e.get(x+'Key'):e.get('Color') for e in theme.iter(u+'SolidColorBrush')}
def lum(color):
 values=[int(color[i:i+2],16)/255 for i in (1,3,5)]
 values=[v/12.92 if v <= .04045 else ((v+.055)/1.055)**2.4 for v in values]
 return sum(v*w for v,w in zip(values,(.2126,.7152,.0722)))
def contrast(a,b):
 a,b=sorted((lum(brush[a]),lum(brush[b])))
 return (b+.05)/(a+.05)
assert contrast('Ink','Surface') >= 7
assert contrast('Muted','Surface') >= 7
assert brush['Accent']==brush['Ink'], 'installer must stay neutral'
styles={e.get('TargetType'):e for e in theme.iter(u+'Style')}
checkbox=ET.tostring(styles['CheckBox'],encoding='unicode')
for value in ('TemplateBinding Foreground','CheckMark','IsChecked','IsKeyboardFocused','DynamicResource Ink','DynamicResource Surface'):
 assert value in checkbox,value
scroll=ET.tostring(styles['ScrollBar'],encoding='unicode')
for value in ('PART_Track','ViewportSize','Mode=TwoWay','ScrollBar.PageUpCommand','ScrollBar.PageDownCommand','Thumb','IsDragging'):
 assert value in scroll,value
window=(r/'Rapid.Setup/MainWindow.xaml').read_text()
code=(r/'Rapid.Setup/MainWindow.xaml.cs').read_text()
assert 'VersionText' not in window+code
for old in ('A fresh start.', 'A faster flow.', 'Make it rapid.', 'See you around.', 'OPEN WITH RAPID', 'PROGRAM LOCATION'):
 assert old not in window+code,old
assert 'Install Rapid' in window and 'Setup failed' in code and 'Installation complete' in code
assert 'Foreground="{DynamicResource Accent}"' not in window
assert 'VerticalScrollBarVisibility="Auto"' in window and 'HorizontalScrollBarVisibility="Disabled"' in window
print(f'PASS: neutral setup, no eyebrow/promotional copy, explicit check/focus states and theme scrollbar; text contrast {contrast("Ink","Surface"):.1f}:1, secondary text {contrast("Muted","Surface"):.1f}:1')
