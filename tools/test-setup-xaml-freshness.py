#!/usr/bin/env python3
"""Real WPF markup compilation, including source copies with deliberately old timestamps."""
from pathlib import Path
import argparse, subprocess, tempfile, os, time
r=Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');a=p.parse_args()
with tempfile.TemporaryDirectory(prefix='rapid-wpf-freshness-') as t:
 d=Path(t)
 (d/'Fixture.csproj').write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0-windows</TargetFramework><UseWPF>true</UseWPF><EnableWindowsTargeting>true</EnableWindowsTargeting><Nullable>enable</Nullable></PropertyGroup><Import Project="{r/'tools/Setup-Xaml-Source.targets'}" /></Project>''')
 xaml=d/'Panel.xaml';cs=d/'Panel.xaml.cs'
 def markup(names):
  return '<UserControl x:Class="Fixture.Panel" xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"><StackPanel>' + ''.join(f'<CheckBox x:Name="{n}" />' for n in names) + '</StackPanel></UserControl>'
 def code(names):
  return 'namespace Fixture { public partial class Panel : System.Windows.Controls.UserControl { public Panel() { InitializeComponent(); '+''.join(n+'.IsChecked = false;' for n in names)+' } } }'
 def build(ok=True):
  result=subprocess.run([a.dotnet,'build',str(d/'Fixture.csproj'),'-p:UseSharedCompilation=false','--nologo'],capture_output=True,text=True)
  if (result.returncode==0)!=ok:raise AssertionError(result.stdout+result.stderr)
  return result.stdout
 xaml.write_text(markup(['Original']));cs.write_text(code(['Original']));build()
 generated=next((d/'obj').rglob('Panel.g.cs'));stamp=next((d/'obj').rglob('rapid-setup-xaml.stamp'))
 old_stamp=stamp.read_text();before=generated.stat().st_mtime_ns
 build();assert generated.stat().st_mtime_ns==before,'unchanged build regenerated XAML'
 print('PASS: initial WPF build and unchanged incremental markup compilation',flush=True)
 names=['Original','Associations','TorrentAssociation','MagnetAssociation','MagnetProtocolAssociation']
 xaml.write_text(markup(names));cs.write_text(code(names))
 old=time.time()-86400;os.utime(xaml,(old,old));os.utime(cs,(old,old))
 output=build();assert 'Setup XAML content changed' in output
 for n in names:assert n in generated.read_text(),n
 assert stamp.read_text()!=old_stamp
 print('PASS: old-timestamp XAML copy regenerates all four missing association fields and compiles consumer',flush=True)
 good_stamp=stamp.read_text();xaml.write_text('<broken');os.utime(xaml,(old,old));build(False)
 assert stamp.read_text()==good_stamp,'failed markup build committed its stamp'
 xaml.write_text(markup(names));os.utime(xaml,(old,old));build()
 print('PASS: failed markup does not commit freshness stamp; restoring valid XAML builds',flush=True)
