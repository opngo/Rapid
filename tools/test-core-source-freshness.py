#!/usr/bin/env python3
"""Isolated MSBuild regression: copied source with old timestamps must refresh Core APIs.
No GUI, user data or repository source is modified. Uses temporary plain .NET projects.
"""
from pathlib import Path
import argparse, os, shutil, subprocess, tempfile
root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--dotnet', default='dotnet')
args = parser.parse_args()
with tempfile.TemporaryDirectory(prefix='rapid-source-freshness-') as temporary:
    fixture = Path(temporary)
    (fixture/'tools').mkdir(); (fixture/'Core').mkdir(); (fixture/'Client').mkdir()
    shutil.copyfile(root/'tools/Core-Source.targets', fixture/'tools/Core-Source.targets')
    (fixture/'Core/Core.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><Import Project="../tools/Core-Source.targets" /></Project>''')
    (fixture/'Client/Client.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup><ItemGroup><ProjectReference Include="../Core/Core.csproj" /></ItemGroup></Project>''')
    source = fixture/'Core/TransferVisuals.cs'; consumer = fixture/'Client/Program.cs'
    source.write_text('namespace Rapid.Core; public static class TransferVisuals { public static string Color(string value, string fallback) => value; }')
    consumer.write_text('Console.WriteLine(Rapid.Core.TransferVisuals.Color("old", ""));')
    def build(project, succeeds=True):
        result = subprocess.run([args.dotnet, 'build', str(project), '--nologo', '-p:UseSharedCompilation=false'], capture_output=True, text=True, timeout=90)
        assert (result.returncode == 0) == succeeds, result.stdout + result.stderr
        return result.stdout + result.stderr
    build(fixture/'Client/Client.csproj')
    dll = fixture/'Core/bin/Debug/net10.0/Core.dll'
    stamp = fixture/'Core/obj/Debug/net10.0/rapid-core-source.stamp'
    first_stamp = stamp.read_text(); first_time = dll.stat().st_mtime_ns
    unchanged = build(fixture/'Client/Client.csproj')
    assert 'source content changed' not in unchanged and dll.stat().st_mtime_ns == first_time, unchanged
    print('PASS: unchanged build retains normal incremental compilation')
    old_time = source.stat().st_mtime - 86400
    source.write_text((root/'Rapid.Core/TransferVisuals.cs').read_text())
    os.utime(source, (old_time, old_time))
    consumer.write_text('using Rapid.Core; if (SelectionHighlight.DefaultOpacity != .14 || TransferVisuals.SettingsColor("system", "", true) != "System") return 1; Console.WriteLine("current APIs resolved"); return 0;')
    updated = build(fixture/'Client/Client.csproj')
    assert 'source content changed' in updated and stamp.read_text() != first_stamp, updated
    executed = subprocess.run([args.dotnet, str(fixture/'Client/bin/Debug/net10.0/Client.dll')], capture_output=True, text=True, timeout=15)
    assert executed.returncode == 0 and 'current APIs resolved' in executed.stdout, executed.stdout + executed.stderr
    print('PASS: timestamp-preserving copy rebuilds DLL/reference and consumer resolves both previously missing APIs')
    good = source.read_text(); committed = stamp.read_text()
    source.write_text(good + '\nthis is deliberately invalid C#;\n'); os.utime(source, (old_time, old_time))
    build(fixture/'Core/Core.csproj', succeeds=False)
    assert stamp.read_text() == committed, 'failed compile must not commit source stamp'
    source.write_text(good); os.utime(source, (old_time, old_time))
    build(fixture/'Client/Client.csproj')
    print('PASS: compile failure does not poison the content stamp; corrected copied source builds')
    marker = fixture/'Core/Extra.cs'
    marker.write_text('namespace Rapid.Core; public sealed class Extra { }'); os.utime(marker, (old_time, old_time))
    assert 'source content changed' in build(fixture/'Client/Client.csproj')
    marker.unlink()
    assert 'source content changed' in build(fixture/'Client/Client.csproj')
    print('PASS: added/deleted source files invalidate the compiled engine even with old timestamps')
