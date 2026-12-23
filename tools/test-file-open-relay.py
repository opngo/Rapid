#!/usr/bin/env python3
"""Execute the actual same-user file relay without launching WinUI or changing associations."""
from pathlib import Path
import argparse, tempfile, subprocess
r=Path(__file__).resolve().parents[1]
a=argparse.ArgumentParser();a.add_argument('--dotnet',default='dotnet');args=a.parse_args()
with tempfile.TemporaryDirectory(prefix='rapid-file-relay-') as temp:
 p=Path(temp)
 (p/'Check.csproj').write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><Compile Include="{r/'Rapid.App/Services/FileOpenRelay.cs'}" Link="FileOpenRelay.cs" /></ItemGroup></Project>''')
 (p/'Program.cs').write_text('''using Rapid.App.Services;
var inputs = new[] { @"C:\\space folder\\name.torrent", @"C:\\space folder\\name.magnet", "magnet:?xt=urn:btih:0123456789012345678901234567890123456789&dn=Test%20Name", "https://example.test/file.exe", "--tray", "--bad.torrent" };
var supported = FileOpenRelay.Supported(inputs);
if (!supported.SequenceEqual(inputs.Take(3))) throw new Exception("Unsupported arguments passed activation filter.");
if (FileOpenRelay.Supported(Enumerable.Repeat("one.torrent", 100)).Length != 32) throw new Exception("Missing count bound.");
if (FileOpenRelay.Supported([new string('a', 40000) + ".torrent"]).Length != 0) throw new Exception("Missing size bound.");
using var cancel = new CancellationTokenSource();
var received = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
var listener = FileOpenRelay.ListenAsync(paths => received.TrySetResult(paths), cancel.Token);
await Task.Run(() => FileOpenRelay.Send(supported));
var result = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
if (!result.SequenceEqual(supported)) throw new Exception("Relay changed paths, spaces, signature or magnet query.");
cancel.Cancel(); await listener.WaitAsync(TimeSpan.FromSeconds(5));
Console.WriteLine("PASS: actual same-user pipe transfers exact torrent/magnet paths and links; rejects unsupported/oversized arguments, caps batches and cancels cleanly.");
namespace Rapid.App { internal static class App { internal static void Log(string text) { } } }
''')
 subprocess.run([args.dotnet,'run','--project',str(p/'Check.csproj'),'-p:UseSharedCompilation=false','--nologo'],check=True)
