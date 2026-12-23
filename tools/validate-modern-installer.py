#!/usr/bin/env python3
"""Source/pipeline checks. Native Windows setup acceptance is still required."""
from pathlib import Path
import xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
ui=(root/'Rapid.Setup/MainWindow.xaml').read_text()
code=(root/'Rapid.Setup/MainWindow.xaml.cs').read_text()
app=(root/'Rapid.Setup/App.xaml.cs').read_text()
engine=(root/'Rapid.Setup/SetupEngine.cs').read_text()
pack=(root/'installer/build-packages.ps1').read_text()
nsis=(root/'installer/rapid.nsi').read_text()
project=(root/'Rapid.Setup/Rapid.Setup.csproj').read_text()
for path in (root/'Rapid.Setup').glob('*.xaml'): ET.parse(path)
ET.parse(root/'Rapid.Setup/Rapid.Setup.csproj'); ET.parse(root/'Rapid.Setup/app.manifest')
assert 'WindowChrome' in ui and 'WindowStyle="None"' in ui
assert 'ProgressBar' in ui and 'IsIndeterminate="True"' in ui
assert 'Minimum="0" Maximum="100"' not in ui and 'Task.Delay' not in code
assert 'SystemParameters.HighContrast' in app and 'ClientAreaAnimation' in code
assert 'MessageBoxResult.No' in code and 'action == SetupAction.Uninstall && DeleteData.IsChecked == true' in code
assert 'if (busy) e.Cancel = true' in code
assert 'await child.WaitForExitAsync()' in engine and 'child.ExitCode != 0' in engine
assert 'CreateNoWindow = true' in engine and 'UseShellExecute = false' in engine
assert 'File.Exists(Path.Combine(InstallDirectory, "Rapid.App.exe"))' in engine
assert 'File.Copy(own, copy)' in app and 'Another rapid setup is already open' in app
assert 'No installed copy of rapid was found' in app
assert 'Rapid.Setup\\Rapid.Setup.csproj' in pack and '/DRAPID_MODERN=1' in pack
assert pack.index("$maintenanceHost =") < pack.index("$enginePath =") < pack.index("$modernHost =")
assert 'RapidSetupEngine=$enginePath' in pack and 'Copy-Item -LiteralPath (Join-Path $modernHost' in pack
assert 'Setup.exe$\\" --uninstall' in nsis and 'QuietUninstallString' in nsis and 'Maintenance.exe' in nsis
assert 'RapidEngineLock' in nsis and 'CreateMutexW' in nsis
assert 'SetErrorLevel 1' in nsis and '/SD IDOK' in nsis
assert 'Microsoft.WindowsDesktop.App' not in project or 'UseWPF' in project
assert '<UseWPF>true' in project and '<PublishSingleFile>true' in project
assert 'SetupRuntimeConfigPath' in (root/'installer/write-third-party-notices.ps1').read_text()
print('PASS: modern WPF setup, real activity, consent/default retention, awaited silent backend, fixed paths, maintenance relocation, signing/build order and runtime-license inventory')
