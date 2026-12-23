# tools

Helpers for testing Rapid. None of them ship with the app.

| File | What it does |
|---|---|
| `testserver.js` | A deterministic HTTP server. The body is generated (byte `i` is `i % 251`), so a misplaced write is detectable at any offset. Flags: `--size`, `--throttle` (bytes/s per connection), `--no-range`, `--flaky`, `--slow-first`, `--stall-first`, `--max-concurrent` (503 beyond N parallel ranges). Run with `node tools/testserver.js --port 8099`. |
| `verify.js` | Checks a downloaded file against the test server's pattern and reports the first wrong offset. `node tools/verify.js <file> [expectedSize]`. |
| `handoff-test.js` | Exercises the browser handoff endpoint the way the extension does, and the ways a hostile page would. Run with the app open. |
| `media-test.js` | Runs shared extension media-detection and header-refresh checks without a browser. Run with `node tools/media-test.js`. |
| `capture-test.js` | Runs Chromium request-method, acceptance, decline, error, cancellation and worker-restart regressions. Run with `node tools/capture-test.js`. |
| `popup-test.js` | Exercises the actual popup controller: tab isolation, filtering, handoff payloads, failure feedback, concurrent updates and connection states. Run with `node tools/popup-test.js`. |
| `popup-preview.js` | Serves the real popup assets with simulated browser APIs at `http://127.0.0.1:8107/`. Run with `node tools/popup-preview.js`; optional `?state=offline`, `unpaired`, `paused`, `empty` or `browser`. A layout fixture, not an installed-extension test. |
| `screenshot.ps1` | Captures the app's window to a PNG from the screen. Whatever is on top of it is captured too. |
| `capture.ps1` | Captures one window by title with `PrintWindow`, so only that window comes back, even if something is covering it. `.\tools\capture.ps1 -TitleLike "New download" -Out shot.png`. |

The automated suite (`dotnet run --project Rapid.Tests`) starts and stops `testserver.js`
itself, so it needs Node.js on the PATH but nothing else.

HLS regressions generate local fixtures with ffmpeg and inspect the results with ffprobe.
They cover MPEG-TS, fragmented MP4, byte ranges, separate audio, MP3 audio, AES-128,
and unusual segment extensions. Install ffmpeg/ffprobe on PATH to run those checks;
they are skipped when ffmpeg is unavailable. To run only the release regressions:
`dotnet run --project Rapid.Tests -- --release-regressions`.

Connection-policy regressions can be run with
`dotnet run --project Rapid.Tests -- --connection-policy`. They check shared host
budgets across independent clients, bounded resume, server retry delays, permanent
failures, scaling down after a throughput plateau, cancellation and settings changes.


## 1.6.9 tray update

For 1.6.9 tray/source consistency, run `python tools/validate-tray-menu.py`, `python tools/validate-settings-icons.py`, `python tools/validate-redesign.py` and `python tools/validate-website.py`. These are portable structural checks, not Windows runtime acceptance.


## Headless CLI and static-site mirror — 1.6.9

- `python tools/test-cli.py --dotnet dotnet`: local subprocess/ranged HTTP fixture for live snapshots, session-owner exclusion, cancellation, exact resume bytes, list/watch and GUI-store isolation. Uses temporary data/output only; no public server. Unix Ctrl+C is automated; native Windows console delivery remains manual.
- `dotnet run --project Rapid.Tests -- --cli`: parser/ASCII, journal/GUI guards, public transport budgets and real-engine static mirror tests.
- `tools/rapid-cli.ps1` is the legacy running-GUI command adapter, not the headless CLI. New commands/build/limits: [clisyntax.md](../clisyntax.md).

Run `python tools/validate-cli.py` for headless-host, store/owner isolation, read-only app projection, public transport, packaging and documentation structure checks.

`python tools/validate-ui-polish.py` checks rounded header/confirmation controls, badge-only non-lifting drag wiring, subtle migrated selection/slider, all eight native picker drafts and high-contrast precedence. Portable only; native Windows acceptance is separate.


### Core source-copy freshness

`Core-Source.targets` is imported by `Rapid.Core.csproj` and hashes compile-input contents before CoreCompile's timestamp check. Copy the tools folder together with the Core project. It only invalidates generated intermediate assemblies and preserves unchanged incremental builds; it does not touch app data or downloads.

Run `python tools/test-core-source-freshness.py --dotnet dotnet` for isolated old-timestamp source-copy/API-reference, unchanged-build, failed-compile and added/deleted-file regressions. `pwsh -File tools/test-build-diagnostics.ps1` also tests the specific stale/mismatched Core appearance-API diagnostic hint. A full-source replacement and `Build-Installer.ps1 -Clean` are recommended after the reported missing SelectionHighlight/SettingsColor failure.

### 1.6.9 menu/category/navigation regression checks

`python3 tools/test-category-icons.py --dotnet <dotnet-path>` checks download-menu icon/check-column structure, explicit Show/Hide state commands, accessible category labeling, release metadata, and executes the actual C# category-icon resolver against nine defaults plus three custom/renamed rules. `python3 tools/validate-settings-icons.py` checks retained option vectors and all 16 native Windows navigation glyph mappings. These are portable checks, not Windows rendering/keyboard/DPI acceptance.


### Browser capture / downloading again

- `node tools/context-menu-test.js`: executes the real right-click handler with linked media, blob/data sources, exact signed URLs, tab-bound headers, frame referrers and connection failures.
- `node tools/capture-test.js`: executes Chromium download handoff and the real header sanitizer, including custom authorization, no fake redirect Referer, GET method history, decline/failure and deferred acceptance.
- `dotnet run --project Rapid.Tests -- --browser-downloads`: real HTTP-service duplicate/re-download/pause-resume byte tests, concurrent single-stream reservation, edited-capture session boundaries and binary-to-HTML/XHTML rejection.
- `python3 tools/validate-capture-fixes.py`: capture prompt wiring and metadata-probe skip contracts. Native Windows/Chrome acceptance remains separate.


### Torrent drop popup

`python3 tools/validate-torrent-popup.py` checks native tree/search/selection-state contracts, responsive panels, destination/free-space/hash information and confirmation-gated handoff. `dotnet run --project Rapid.Tests -- --torrents` exercises real native loopback transfers, selected files and pause/resume. These do not substitute for Windows TreeView/picker/keyboard/DPI acceptance.


### Explorer associations / supplied file artwork

- `python3 tools/build-file-icon.py` reproduces the 7-resolution Explorer ICO from the preserved supplied PNG (requires Pillow). It does not replace the app logo.
- `python3 tools/validate-file-associations.py` checks opt-in UI, per-user/default-safe registration contracts, icon sizes/payload, bounded magnet-file parsing and cold/warm activation wiring.
- `python3 tools/test-file-open-relay.py --dotnet <path>` executes the actual CurrentUserOnly named-pipe sender/receiver, exact path/URI retention, batch/length limits and cancellation without WinUI or registry modification.
- `dotnet run --project Rapid.Tests -- --modern-setup` covers explicit flag forwarding and safe install/repair/uninstall defaults. Native Windows Explorer/Default apps/uninstall acceptance is separate.


### Setup XAML cache correction (1.6.9)

If Setup reports missing `Associations`, `TorrentAssociation`, `MagnetAssociation` or `MagnetProtocolAssociation`, replace the **complete Rapid.Setup and tools folders**, including both `MainWindow.xaml` and `MainWindow.xaml.cs`, then run `pwsh -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1 -Clean`. The Setup project now hashes XAML content before WPF markup compilation so older copied timestamps cannot silently retain obsolete generated fields. `python3 tools/test-setup-xaml-freshness.py --dotnet <dotnet-path>` tests real WPF generation, unchanged incrementality, old-timestamp source replacement and failure/recovery. Prune-package data fallback messages are not the cause of the missing-control build errors.


### Launch accessibility / setup appearance and activity regressions

`python3 tools/test-accessibility-startup.py --dotnet <path>` executes production watcher methods with a fault-injected WinRT event source, including the supplied 0x80070490 failure, activation fallback, unsubscribe failure and callbacks after close. It also checks safe Win32 query wiring and persistent fixed-footer installer activity. `python3 tools/validate-setup-appearance.py` computes normal-palette text contrast and verifies explicit checkbox/focus/scrollbar templates and removal of eyebrow/promotional/accent text. These do not simulate native Windows rendering or installer execution.
