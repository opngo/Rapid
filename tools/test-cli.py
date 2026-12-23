#!/usr/bin/env python3
"""Local end-to-end CLI fixture. No public network or Windows GUI required.
Usage: python tools/test-cli.py --dotnet dotnet
Builds Rapid.Cli unless --no-build. Temporary downloads/data are isolated and removed.
"""
import argparse, hashlib, http.server, json, os, pathlib, signal, subprocess, tempfile, threading, time
root = pathlib.Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument('--dotnet', default='dotnet')
parser.add_argument('--no-build', action='store_true')
args = parser.parse_args()
if not args.no_build:
    subprocess.run([args.dotnet, 'build', str(root/'Rapid.Cli'), '-p:UseSharedCompilation=false', '--nologo'], check=True)
command = [args.dotnet, str(root/'Rapid.Cli/bin/Debug/net10.0/rapid.dll')]
payload = bytes(range(256)) * (16 * 1024 * 1024 // 256)
ranges = []
class Fixture(http.server.BaseHTTPRequestHandler):
    def log_message(self, *_): pass
    def do_GET(self):
        if self.path != '/file.bin':
            self.send_error(404); return
        first, last = 0, len(payload)-1
        header = self.headers.get('Range')
        if header:
            spec = header.removeprefix('bytes=').split('-')
            first = int(spec[0]); last = int(spec[1]) if len(spec)>1 and spec[1] else last
            ranges.append((first,last))
        self.send_response(206 if header else 200)
        if header: self.send_header('Content-Range', f'bytes {first}-{last}/{len(payload)}')
        self.send_header('Content-Length',str(last-first+1))
        self.send_header('Content-Type','application/octet-stream')
        self.send_header('ETag','"rapid-cli-fixture-1"')
        self.end_headers()
        try:
            for n in range(first,last+1,65536):
                self.wfile.write(payload[n:min(last+1,n+65536)]); self.wfile.flush()
                if last-first>1: time.sleep(.02)
        except (BrokenPipeError,ConnectionResetError): pass
server = http.server.ThreadingHTTPServer(('127.0.0.1',0),Fixture)
threading.Thread(target=server.serve_forever,daemon=True).start()
def run(arguments, expected=0):
    result = subprocess.run(command+arguments,text=True,capture_output=True,timeout=40)
    assert result.returncode==expected,(arguments,result.returncode,result.stdout,result.stderr)
    return result
try:
    with tempfile.TemporaryDirectory(prefix='rapid-cli-e2e-') as temporary:
        temp=pathlib.Path(temporary); data=temp/'data'; data.mkdir(); output=temp/'files'
        original='[{"Id":"gui-owned-sentinel"}]'
        (data/'downloads.json').write_text(original)
        version=run(['version']); assert '1.6.9' in version.stdout
        help_result=run(['help']); assert 'mirror URL' in help_result.stdout and 'clisyntax.md' in help_result.stdout
        art=run(['mascot','--no-color']).stdout
        assert all(c in '\r\n' or 32<=ord(c)<=126 for c in art) and '||:||' in art and '#+' in art
        run(['get','https://example.com/a','-n','100'],2)
        run(['discover','http://127.0.0.1/','--dry-run','--data-dir',str(data),'--plain'],2)
        # Start one slow ranged file, wait for a published live progress sample, then Ctrl+C.
        url=f'http://127.0.0.1:{server.server_port}/file.bin'
        cli=subprocess.Popen(command+['get',url,'-o',str(output),'-n','1','--data-dir',str(data),'--plain'],stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True)
        snapshot=None; deadline=time.monotonic()+15
        while time.monotonic()<deadline and cli.poll() is None:
            for path in (data/'cli-sessions').glob('*.session.json'):
                value=json.loads(path.read_text())
                if any(j['Entry']['BytesCompleted']>0 for j in value['Jobs']): snapshot=value
            if snapshot: break
            time.sleep(.1)
        assert snapshot is not None,'no live published progress'
        session=snapshot['Id']
        assert any(j['Status']==2 for j in snapshot['Jobs']),'live downloading state'
        # Concurrent owner must fail before starting a second transfer.
        run(['resume',session,'--data-dir',str(data),'--plain'],1)
        if os.name=='nt':
            # Programmatic Ctrl+C delivery requires a Windows console group. Test manually there.
            cli.terminate(); cli.communicate(timeout=10)
        else:
            cli.send_signal(signal.SIGINT)
            out,err=cli.communicate(timeout=35)
            assert cli.returncode==130,(cli.returncode,out,err)
            assert '\x1b' not in out,'redirected plain output must not contain cursor/color controls'
        journal=json.loads((data/'cli-sessions'/f'{session}.session.json').read_text())
        assert journal['Jobs'][0]['Entry']['BytesCompleted']>0,'progress retained'
        resumed=run(['resume',session,'--data-dir',str(data),'--plain'])
        file=output/'file.bin'
        assert hashlib.sha256(file.read_bytes()).digest()==hashlib.sha256(payload).digest(),'byte-identical native engine output'
        assert len(list(output.glob('file*.bin')))==1,'resume must not make a duplicate file'
        assert any(first>0 for first,last in ranges),'resumed byte-range requests'
        listing=run(['list','--json','--data-dir',str(data)])
        listed=json.loads(listing.stdout)
        assert listed[0]['Id']==session and listed[0]['Jobs'][0]['Status']=='Complete'
        run(['watch',session,'--plain','--data-dir',str(data)])
        assert (data/'downloads.json').read_text()==original,'GUI list must never be overwritten'
        assert (data/'cli-sessions'/f'{session}.downloads.json').exists(),'separate resume journal'
        print('PASS: CLI help/artwork/validation, live snapshots, owner exclusion, Ctrl+C, native ranged resume, exact bytes, list/watch, GUI-store isolation')
finally:
    server.shutdown(); server.server_close()
