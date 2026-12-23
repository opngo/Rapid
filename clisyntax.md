# rapid CLI syntax

**Version 1.6.9 · .NET 10 · shared `Rapid.Core` engine · no GUI required**

The CLI is a real console executable (`rapid.exe` on Windows), not a web view or a PowerShell wrapper around the GUI. It hosts `DownloadService` on `SerialSynchronizationContext` and uses the same native HTTP engine, range/validator resume checks, connection budgets and bandwidth limiter as the app. Closing the app does not stop a CLI-owned transfer. Closing the owning terminal/process does; this is not an always-on service.

There is less UI work when no GUI is running. **Higher network throughput is not guaranteed**: server limits, connection policy, disk and network conditions still determine download speed. No benchmark claim is made.

## Build and run

From the repository root, with the .NET 10 SDK:

```powershell
dotnet run --project Rapid.Cli -- help
dotnet run --project Rapid.Cli -- get "https://example.com/file.zip" -o "D:\Downloads\cli"
dotnet publish Rapid.Cli -c Release -r win-x64 --self-contained true -o artifacts/cli
.\artifacts\cli\rapid.exe help
```

The CLI has no WinUI dependency; its managed host also builds on Linux/macOS with .NET 10. Windows app integration and Windows packaging still need native acceptance testing. SDK builds restore the existing core dependencies from NuGet.

`Run-Rapid.ps1` and the installer build publish a separate `cli/` payload beside the GUI, including this reference. The installer build checks that GUI/CLI contain the same engine assembly. In the app: **Settings → Command line & storage → Install command**, then open a new terminal. This installs a small `rapid.cmd` launcher in the user's PATH, targeting that bundled executable and the app's data directory. It does **not** start the GUI. Reinstall the launcher after moving the app or switching data storage. A build without the bundled CLI reports a clear installation error instead of silently installing the old GUI-only adapter.

No elevation, HTTP management port, global service or background daemon is installed by the CLI.

## Command summary

```text
rapid get URL [URL ...] [-o DIR] [-n N] [-j N] [--name FILE]
rapid add URL [URL ...]                  alias for get
rapid mirror URL [-o EMPTY_DIR] [--pages N] [--depth N] [--files N]
rapid discover URL [--extensions LIST] [-o DIR] [--pages N] [--depth N]
rapid discover URL --dry-run [--json]
rapid resume SESSION
rapid list [--json]
rapid watch SESSION
rapid mascot
rapid version
rapid help
```

Quote URLs containing `&`, `?`, spaces or other shell metacharacters. Quote paths containing spaces. Options follow the command; `--` ends option parsing. `--help` displays the general reference.

`SESSION` is the complete 32-character session ID printed by the CLI, not a GUI row ID. `rapid list` finds IDs. Short/ambiguous IDs and path-shaped IDs are rejected.

## Download files

```powershell
rapid get "https://example.com/releases/archive.zip" -o "D:\Downloads\release"
rapid get "https://example.com/a.bin" "https://example.com/b.bin" -n 8 -j 2
rapid get "https://example.com/download?id=123" --name archive.zip
rapid get "https://example.com/manual" --name manual.html --plain
rapid get "https://example.com/large.bin" --limit-kib 2048
```

- Accepts 1–2000 HTTP(S) file URLs without embedded `user:password` credentials. Ordinary direct `get` may use local/private HTTP endpoints; public-only rules apply to **site** commands.
- Defaults: up to **8 connections per file**, **4 simultaneous files**. Adaptive connections and the existing engine/host budget can use fewer. `-n` does not force segmentation if the server cannot support safe ranges.
- Uses existing network preferences, proxy routing, applicable locally saved site credentials and speed limit where supported by the core. It does not write GUI settings, run GUI finish actions, start GUI schedules or resume GUI jobs. CLI automatic whole-job retries are disabled so a failed foreground command terminates deterministically; native transfer retries still apply to direct files.
- `--name` is only for a single `get` URL and must be a filename, not a path. Existing unrelated files are not overwritten; the engine chooses a clash-free name.
- HTTP files are saved as raw files: `.torrent`, media playlists and JavaScript are **not** handed to torrent/ffmpeg/yt-dlp engines. CLI video extraction, magnet downloads and FTP commands are not implemented in this CLI revision; use the GUI for those workflows.
- Extensionless HTML should use an explicit `.html` name or `mirror`. The existing sign-in-page guard otherwise refuses unexpected HTML rather than claiming a successful binary download.

Default output is `./downloads/rapid-SESSION_PREFIX/`, isolating sessions. Set `-o` to choose another folder. One CLI owner can write a given output root at a time. Do not point a concurrent GUI transfer at the same destination file; the core also uses exclusive file creation/owned resume paths to protect existing data.

## Mirror a public website

```powershell
rapid mirror "https://example.com/docs/" -o ".\offline-docs"
rapid mirror "https://example.com/" -o ".\offline-site" --pages 50 --depth 3 --files 800 --max-mib 256
```

This downloads **discoverable static site data**: pages, directly referenced stylesheets, scripts, images, source/poster/srcset resources, fonts and other CSS `url()`/`@import` assets, plus linked same-origin files within the selected bounds. The crawl never evaluates downloaded scripts. HTML/CSS links to successfully downloaded resources are rewritten to local relative paths, preserving fragments and query-specific identities. Remote paths cannot choose output paths: deterministic hashed filenames live under `pages/` and `assets/`.

Open **`index.html`** in the output folder when done. **`rapid-mirror.json`** records the URL→local-file map, counts, excluded links and whether traversal limits were reached. Reaching a scope/depth/file/page limit is a successful **bounded mirror**, not a promise of a complete site. The final panel reports limits; inspect the manifest before relying on offline completeness. Failed transfers, robots errors and exceeded byte/time budgets return a failure status. Partial files may remain on failure; no usable offline entry is promised until final rewriting finishes.

### Mirror boundaries

- **Public HTTP(S), standard ports, one exact origin**. All resolved IPs must be public; connections are pinned to the validated IP to prevent DNS rebinding into local/private networks. Different hosts, schemes and ports are different origins, including CDN subdomains.
- **No redirects**: use the final canonical seed URL. Redirected pages/resources fail rather than silently widening the crawl or fetching another address.
- Pages stay in the seed's directory subtree. Same-origin assets may be elsewhere on that origin. Ordinary anchors with no extension or `.html`/`.htm`/`.xhtml` are followed as pages; other anchor targets are treated as files.
- `robots.txt` is checked first; missing `404` means no rules. Access errors/unreadable robots fail closed. Wildcard and rapid-specific restrictions use the core's conservative rule matching. At least **1 second between resource starts**, increased by a declared crawl delay (up to 120 seconds). Metadata probes and the transfer for one resource are part of that resource; this is not a one-request-per-second wire guarantee.
- Defaults: **20 pages, depth 2, 500 total files, 100 MiB cumulative response bytes**. Hard limits: 100 pages, depth 4, 2000 files, configurable total up to 4096 MiB; **32 MiB per resource**, **2 MiB per parsed HTML/CSS file**, **256 KiB robots**, 10,000 requests and **10 minutes for the entire mirror**. Body budgets count actual consumed response bytes, including retries; one extra detection byte may be read when identifying overflow. Probes can receive headers/unused socket bytes that do not become saved bodies.
- Site transfers use **one file and one connection at a time**. `-n`/`-j` are direct-download settings, not crawler acceleration. Compressed wire representations are rejected rather than interpreted with misleading offsets/budgets.
- Output must be empty except for the CLI's own lock file. Symbolic-link/junction output paths are refused. No local files are overwritten. On cancellation/failure, retry into a **new empty folder**; site-session resume/finalization is not implemented.

### What “full data” does not mean

A public crawler cannot obtain server source code, databases, private account data, unlinked resources, access-controlled data, or a JavaScript application's runtime state. There is no login/CAPTCHA/paywall bypass, form submission, browser automation, arbitrary cross-origin asset fetch or hidden endpoint discovery.

Parsing is bounded, best-effort **static HTML/CSS**, not a complete browser DOM/CSS implementation. Remote `<base>` tags are ignored during discovery and removed when rewriting; base-dependent sites may be incomplete. Dynamic URLs, CSS escapes, complex/data-URL srcsets, non-UTF-8 markup, JavaScript module import graphs, service workers, manifests, source maps and streaming media dependencies are not fully reconstructed. Inline style/script edge cases can exceed best-effort parsing. Scripts are stored as opaque files, not analyzed for URLs. Links outside the mirrored scope remain unchanged; missing pages/assets can still require a network connection.

**Downloaded scripts can execute and make network requests when you open the mirror in a browser. An offline mirror is not a sandbox.** Windows internet-origin marking is retained/reapplied on rewritten pages and the entry document where supported. Use an isolated/offline browser profile for untrusted sites. Only mirror sites you have permission to copy, honoring their terms and load limits.

## Discover and download matching files

```powershell
rapid discover "https://example.com/files/" --extensions pdf,zip --dry-run
rapid discover "https://example.com/files/" --extensions pdf,zip --dry-run --json
rapid discover "https://example.com/files/" --extensions pdf,zip -o ".\papers" --pages 15 --depth 2 --files 100
```

`--dry-run` performs the existing core `SiteExplorer` crawl and lists matching URLs without downloading the discovered files. Without it, matching files are downloaded with `DownloadService`; this mode does **not** mirror pages or rewrite links. Query-sensitive hashed filename prefixes prevent different URLs from colliding.

Discovery retains its existing limits: public same-origin HTTP(S), standard ports, seed-directory scope, robots, at most **50 pages/depth 3**, **1 MiB per HTML page**, **10 MiB crawl response budget**, **2 minutes of discovery**, and at most 2000 discovered URLs. Choose 1–32 comma-separated alphanumeric file extensions. It does not execute scripts, parse arbitrary CSS assets or read private endpoints.

File transfers then have the separate `--max-mib` budget (default 100 MiB), 32 MiB per-resource limit and public same-origin pinned transport. `--files` limits how many matches are downloaded. Declared crawl delay carries forward into file starts; one file/connection at a time. The discovery timeout applies to crawling, not to all subsequent file transfers. `--dry-run` reports discovery notes; an empty result exits nonzero. Discovery can return partial matches with explanatory notes; inspect those before assuming completeness. `--json` is only allowed with `discover --dry-run` or `list`.

## Progress, ASCII interface and cancellation

The interactive terminal has a shaded, offset-shadow **ASCII rapid wordmark**, a small twin-bump/tall-eye **ghost inspired by rapid's logo**, boxed progress bars, percent, saved/total bytes, speed, ETA and job counts. Unknown totals show `?` rather than an invented percent. Up to four jobs are drawn at once; `list --json` exposes all jobs. Updates are capped at four per second; session journals update about once per second. There is no GUI, web renderer or per-character animation loop.

- **Ctrl+C in the owning command:** pause engine workers, retain owned partial files/`.rapid` sidecars, save the session and exit `130`. Cleanup waits up to 30 seconds. A second Ctrl+C forces exit; the next observer normalizes interrupted live rows to paused once the owner lock is released.
- **Ctrl+C in `watch`:** stop observing only; it never cancels the other process's jobs.
- **`--plain`:** append-only progress about every two seconds, plus final status; no ANSI color or cursor controls. Use for screen readers/logs/noninteractive terminals.
- **`--no-color`** or `NO_COLOR`: no color. Interactive cursor updates may still be used; choose `--plain` to disable them too.
- Redirected output/`TERM=dumb` uses append-only, uncolored progress. All rendered filenames/errors are sanitized to printable ASCII to prevent terminal escape/control-sequence injection. JSON uses normal JSON escaping and no artwork.
- `rapid mascot` prints the artwork without starting any transfer.

## Resume and inspect CLI sessions

```powershell
rapid list
rapid list --json
rapid watch 0123456789abcdef0123456789abcdef
rapid resume 0123456789abcdef0123456789abcdef
```

The ID above illustrates syntax: replace it with an actual ID from your own `rapid list` output.

`resume` supports **`get` sessions only** and keeps the original paths. Completed jobs are not downloaded again; paused/failed jobs are made eligible on the shared engine. Byte-range/validator/remote-length checks decide whether existing bytes are reusable. Missing, malformed or out-of-root journals are refused. Output relocation and site-session resume are not supported. The original connection settings are kept on restored jobs; speed-limit/network preferences are read for the new host. A live session/output lease excludes a second owner.

`list` shows CLI journals only, not live GUI-owned jobs. `watch` passively observes one CLI session and exits when its owner stops. A process crash does not permanently leave a row “downloading”: observers use the owner lease, not only a timestamp, to recognize stopped sessions.

## Seeing CLI jobs in the app

The app reads CLI journals from the **same data directory** roughly every two seconds and projects them into the normal download list, including status, byte counts, speed and completion. Details identify the CLI owner/session. CLI rows are **read-only for engine actions in the app**: GUI pause/resume/restart/refresh/remove/queue controls cannot start, mutate or delete those jobs. Use the owning terminal to pause, or `resume SESSION` once it has stopped. Finished files can be opened/revealed/copied; drag-out is disabled for CLI projections to avoid moving a resource while a mirror is finalizing.

The app never launches duplicate workers for projected rows and excludes them from its normal download persistence/export. Closing the GUI does not cancel the CLI owner. The CLI does not require the GUI or write its `downloads.json`.

Data location: normally `%LOCALAPPDATA%\Rapid` on Windows. A CLI published under the app's `cli/` folder recognizes a portable marker in the parent folder. Standalone CLI output does not automatically discover a separate portable app's folder: pass `--data-dir` explicitly to both commands or install the launcher from that app.

```powershell
rapid get "https://example.com/file.zip" --data-dir "D:\rapid\RapidData"
rapid list --data-dir "D:\rapid\RapidData" --json
```

The installed PATH launcher pins the app's selected data path; invoke `cli\rapid.exe` directly if you need a different `--data-dir`. Do not migrate data storage while either GUI or CLI owners are writing it.

### Journal files and privacy

Each session has separate `cli-sessions/SESSION.session.json`, `SESSION.downloads.json` and an owner `.lock`. The session JSON includes live state; the downloads JSON retains paused restore entries. These are atomic per-file writes, **not a global cross-process database transaction**. Snapshots over 8 MiB are ignored by observers. Normalized snapshots are bounded to 2000 jobs/session; the app/list reads the 64 most recently modified sessions up to about 10,000 rows. Older journals remain on disk and can be watched/resumed by their full ID.

No automatic retention deletion is performed. Remove old session files only after that owner has stopped; removing a stopped journal removes its projected rows on the next app refresh, not its downloaded files. Existing journals can contain URL queries, filenames, local paths and failure messages. Protect the data folder; do not post raw JSON publicly. The existing persistence allowlist omits cookies/passwords and most request headers, but **URLs can themselves contain secrets**. Inherit appropriate per-user filesystem permissions; this is a same-user desktop workflow, not an adversarial multi-user management service.

The earlier `tools/rapid-cli.ps1` file remains an explicitly **legacy GUI-control adapter** for existing automation (`pause ID`, `hide ID`, etc.). It still requires a running GUI, has different IDs/commands, and is not the headless CLI or the new installed `rapid` command.

## Options reference

| Option | Scope | Default / bounds |
|---|---|---|
| `-o`, `--output DIR` | get, mirror, discover | `./downloads/rapid-SESSION_PREFIX`; mirror requires empty output |
| `--name FILE` | one get URL | Safe filename only |
| `-n`, `--connections N` | get | 8; 1–32 |
| `-j`, `--jobs N` | get | 4; 1–16 |
| `--limit-kib N` | owning transfer commands | Existing app limit if omitted; 0 unlimited, up to 1,048,576 KiB/s |
| `--extensions LIST` | discover | `jpg,png,pdf,zip`; 1–32 extension tokens |
| `--pages N` | site commands | 20; mirror 1–100, discover 1–50 |
| `--depth N` | site commands | 2; mirror 0–4, discover 0–3 |
| `--files N` | site commands | 500; 1–2000; mirror requires files ≥ pages |
| `--max-mib N` | mirror and discovered-file transfers | 100; 1–4096 MiB; separate from discovery's crawl budget |
| `--dry-run` | discover | Discover URLs only |
| `--data-dir DIR` | data-using commands | Shared per-user/portable data location |
| `--plain` | terminal output | Append-only, no color/cursor controls |
| `--no-color` | terminal output | Also respects `NO_COLOR` |
| `--json` | list / discover --dry-run | Structured result only |

Only use options for their documented scope; presentation/global options do not change crawler concurrency. A speed limit applies to that CLI host, not to the sum of every GUI/CLI process.

## Exit codes and validation

| Code | Meaning |
|---|---|
| `0` | Requested bounded operation completed; site scope exclusions are not a completeness guarantee |
| `1` | Runtime/transfer error, timeout, no discovered matches, or observed failed jobs |
| `2` | Invalid command, arguments or unsupported option combination |
| `130` | First Ctrl+C handled / observation canceled |

Checks:

```powershell
dotnet build Rapid.Cli
dotnet run --project Rapid.Tests -- --cli
python tools/test-cli.py --dotnet dotnet
python tools/validate-cli.py
python tools/validate-redesign.py
python tools/validate-website.py
```

Portable tests exercise argument bounds/ASCII sanitization, owner exclusion/stale-state recovery, GUI projection/store isolation, public transport/budgets, static HTML/CSS extraction/rewriting and a mirror through the real headless service. The local end-to-end fixture drives live progress, Ctrl+C (Unix fixture), native ranged resume, byte-identical output, list/watch and unchanged GUI storage. Native Windows terminal/console cancellation, GUI visuals, mixed-DPI/high-contrast interaction, installer upgrade/repair/uninstall and real-public-site compatibility remain acceptance tasks. Linux cannot execute the Windows XAML compiler; semantic C# checks are not Windows runtime validation.

Current validation: 11/11 CLI tests and the local subprocess/range-resume fixture pass. CLI/WPF setup compile; a self-contained Windows x64 CLI fixture publishes; GUI-reference and CLI payload core DLL hashes match. App C# semantic checks pass with reference-version warnings; native Windows XAML/runtime/installer acceptance is still pending. These are test builds, not a distributed binary release.
