#!/usr/bin/env python3
"""Execute production startup/listener methods with fault-injected Windows event APIs."""
from pathlib import Path
import argparse, subprocess, tempfile
r=Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--dotnet',default='dotnet');a=p.parse_args()
s=(r/'Rapid.App/MainWindow.Design.cs').read_text()
methods=s[s.index('    private Windows.UI.ViewManagement.AccessibilitySettings?'):s.index('    private void ApplyAppearance()')]
program='''using System;
using System.Runtime.InteropServices;
using Windows.UI.ViewManagement;
Rapid.App.MainWindow.Check();
namespace Rapid.App {
 static class App { public static void Log(string value) { } }
 sealed class Queue { public bool TryEnqueue(Action action) { action(); return true; } }
 public sealed partial class MainWindow {
  private readonly Queue DispatcherQueue = new();
  private event EventHandler? Closed;
  private int applied;
  private void ApplyAppearance() { applied++; _lastHighContrast = Services.AccessibilityState.IsHighContrast; }
  private MainWindow() { WatchSelectionContrast(); }
  public static void Check() {
   foreach (var failConstruction in new[] { false, true }) {
    AccessibilitySettings.FailCreate = failConstruction;
    AccessibilitySettings.FailSubscribe = !failConstruction;
    var window = new MainWindow();
    if (window._selectionContrastSubscribed) throw new Exception("Failed subscription marked active.");
    window.RefreshSelectionContrastIfChanged();
    Services.AccessibilityState.IsHighContrast = !Services.AccessibilityState.IsHighContrast;
    window.RefreshSelectionContrastIfChanged();
    if (window.applied != 2) throw new Exception("Activation fallback did not refresh state.");
    window.Closed?.Invoke(window, EventArgs.Empty);
    window.RefreshSelectionContrastIfChanged();
    if (window.applied != 2) throw new Exception("Closed window updated.");
   }
   AccessibilitySettings.FailCreate = AccessibilitySettings.FailSubscribe = false;
   var live = new MainWindow();
   if (!live._selectionContrastSubscribed) throw new Exception("Valid notifications not subscribed.");
   live._selectionContrast!.Raise();
   if (live.applied != 1) throw new Exception("Live event did not update state.");
   AccessibilitySettings.FailRemove = true;
   var settings = live._selectionContrast;
   live.Closed?.Invoke(live, EventArgs.Empty);
   Services.AccessibilityState.IsHighContrast = !Services.AccessibilityState.IsHighContrast;
   settings.Raise();
   if (live.applied != 1 || !live._appearanceClosed) throw new Exception("Late callback touched closed UI.");
   Console.WriteLine("PASS: production watcher survives E_ELEMENTNOTFOUND during construction/subscription, refreshes on fallback, handles live changes, tolerates detach failure and ignores callbacks after close.");
  }
''' + methods + '''
 }
}
namespace Rapid.App.Services { static class AccessibilityState { internal static bool IsHighContrast { get; set; } } }
namespace Windows.UI.ViewManagement {
 public sealed class AccessibilitySettings {
  public static bool FailCreate, FailSubscribe, FailRemove;
  private Action<AccessibilitySettings, object>? handler;
  public AccessibilitySettings() { if (FailCreate) throw new COMException("Element not found", unchecked((int)0x80070490)); }
  public event Action<AccessibilitySettings, object> HighContrastChanged {
   add { if (FailSubscribe) throw new COMException("Element not found", unchecked((int)0x80070490)); handler += value; }
   remove { if (FailRemove) throw new COMException("Already closed", unchecked((int)0x800710DD)); handler -= value; }
  }
  public void Raise() => handler?.Invoke(this, new object());
 }
}
'''
with tempfile.TemporaryDirectory(prefix='rapid-accessibility-startup-') as temp:
 d=Path(temp)
 (d/'Check.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable></PropertyGroup></Project>')
 (d/'Program.cs').write_text(program)
 subprocess.run([a.dotnet,'run','--project',str(d/'Check.csproj'),'-p:UseSharedCompilation=false','--nologo'],check=True)
# Wiring and installer visibility contracts complement the fault injection above.
for path in (r/'Rapid.App').rglob('*.cs'):
 if 'obj' not in path.parts and 'bin' not in path.parts:
  assert 'new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast' not in path.read_text(), path
window=(r/'Rapid.App/Dialogs/WindowAppearance.cs').read_text()
assert 'if (closed) return;' in window and 'window.Activated -= OnActivated' in window
ui=(r/'Rapid.Setup/MainWindow.xaml').read_text()
code=(r/'Rapid.Setup/MainWindow.xaml.cs').read_text()
assert 'x:Name="Activity" Grid.Row="2"' in ui
assert 'Progress.Visibility = Visibility.Collapsed' not in code
assert 'Progress.Visibility = Visibility.Visible;' in code
assert 'Progress.IsIndeterminate = SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast' in code
assert 'Progress.Value = 100' in code and 'child.ExitCode != 0' in (r/'Rapid.Setup/SetupEngine.cs').read_text()
print('PASS: no unguarded WinRT high-contrast reads; utility activation detached on close; footer progress stays visible with reduced motion/high contrast and completes only after verified success.')
