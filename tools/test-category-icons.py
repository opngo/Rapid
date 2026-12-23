#!/usr/bin/env python3
"""Portable tests for the actual UI glyph resolver, plus scoped menu/XAML contracts."""
from pathlib import Path
import argparse, json, os, subprocess, tempfile, xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--dotnet', default='dotnet')
args = parser.parse_args()
xaml = ET.parse(root / 'Rapid.App/MainWindow.xaml').getroot()
ui = '{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'
x = '{http://schemas.microsoft.com/winfx/2006/xaml}'
by_name = {e.get(x+'Name'): e for e in xaml.iter() if e.get(x+'Name')}
assert by_name['CategoryFilter'].tag == ui+'DropDownButton'
assert by_name['CategoryFilter'].get('Background') == 'Transparent'
assert by_name['CategoryFilterIcon'].tag == ui+'FontIcon'
row_menu = by_name['RowMenu']
assert not list(row_menu.iter(ui+'ToggleMenuFlyoutItem')), 'A toggle restores the unwanted check column'
assert by_name['ShowHiddenToggle'].tag == ui+'MenuFlyoutItem'
selection = (root/'Rapid.App/MainWindow.Selection.cs').read_text()
actions = (root/'Rapid.App/MainWindow.Actions.cs').read_text()
assert 'ShowHiddenToggle.IsChecked' not in selection + actions
assert '_showHidden = !_showHidden; UpdateHiddenMenuLabel(); Refresh();' in selection
assert 'Hide hidden downloads' in selection and 'UpdateHiddenMenuLabel();' in actions
source = (root/'Rapid.App/MainWindow.xaml.cs').read_text()
assert 'SetName(CategoryFilter, "File category: " + label)' in source
assert 'ToolTipService.SetToolTip(CategoryFilter, label)' in source
assert 'if (_category is not null && !names.Contains(_category)) _category = null;' in source
for project in ('Rapid.App', 'Rapid.Cli', 'Rapid.Setup'):
    assert ET.parse(root/project/(project+'.csproj')).getroot().find('.//Version').text == '1.6.9'
for browser in ('chromium', 'firefox'):
    assert json.loads((root/'extensions'/browser/'manifest.json').read_text())['version'] == '1.6.9'
print('PASS: menu has one icon column, state-preserving Show/Hide actions, accessible icon-only filter and 1.6.9 metadata', flush=True)
start = source.index('    private static string CategoryGlyph(')
end = source.index('\n    private static readonly', start)
method = source[start:end]
with tempfile.TemporaryDirectory(prefix='rapid-category-icons-') as temp:
    folder = Path(temp)
    (folder/'Check.csproj').write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="{root / 'Rapid.Core/Rapid.Core.csproj'}" /></ItemGroup></Project>''')
    (folder/'Program.cs').write_text('''using Rapid.Core;
class Check {
static void Main() {
  (string? category, string glyph)[] cases = [(null, "\\uE8A5"), ("Video", "\\uE714"), ("Compressed", "\\uF012"), ("Music", "\\uE8D6"), ("Image", "\\uEB9F"), ("Document", "\\uE8A5"), ("eBook", "\\uE8A5"), ("Application", "\\uE7FC"), ("Other", "\\uE8B7")];
  foreach (var (category, glyph) in cases) if (CategoryGlyph(category) != glyph) throw new Exception("Wrong icon: " + category);
  CategoryRules.Use([new() { Name = "My clips", Extensions = ["mkv"] }, new() { Name = "Backups", Extensions = ["7z"] }, new() { Name = "Custom", Extensions = ["abc"] }]);
  if (CategoryGlyph("My clips") != "\\uE714" || CategoryGlyph("Backups") != "\\uF012" || CategoryGlyph("Custom") != "\\uE8B7") throw new Exception("Custom/renamed category icon");
  Console.WriteLine("PASS: 9 default categories and 3 custom/renamed category glyphs (actual C# resolver)");
}
''' + method + '\n}')
    subprocess.run([args.dotnet, 'run', '--project', str(folder/'Check.csproj'), '-p:UseSharedCompilation=false', '--nologo'], check=True, cwd=root, env=os.environ.copy())
