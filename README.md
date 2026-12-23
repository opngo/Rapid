<p align="center">
  <img src="Rapid.App/Assets/rapid-icon.png" width="144" height="144" alt="rapid metallic logo" />
</p>
<h1 align="center">rapid</h1>
<p align="center">
  <a href="CHANGELOG.md"><img src="docs/badges/version.svg" alt="version: 1.6.9" /></a>
  <a href="#run-on-windows"><img src="docs/badges/windows.svg" alt="platform: Windows x64" /></a>
  <a href="Rapid.App/Rapid.App.csproj"><img src="docs/badges/dotnet.svg" alt="framework: .NET 10" /></a>
  <a href="LICENSE"><img src="docs/badges/license.svg" alt="license: Apache-2.0" /></a>
  <a href="#run-on-windows"><img src="docs/badges/source.svg" alt="distribution: source only" /></a>
</p>

Native Windows download manager with a compact single download list, Explorer file-type icons, edge-to-edge row progress, and category filters. Icon-only add dropdown and Settings share a single toolbar with a wide search field, sorting and category filters; download details open in a separate window. Uses the supplied transparent metallic logo across the app, setup, website and browser extensions.

## Website

`website/` is entirely static HTML, CSS and browser JavaScript. Open `website/index.html` directly, or publish the whole `website/` directory to any static host. No Node runtime, packages or build step are needed.

For an optional local HTTP preview (Python 3):

```powershell
cd website
python -m http.server 3000
```

Open `http://localhost:3000`. Keep `index.html`, `style.css`, `shader.js`, `app.js` and `assets/` together. The page renders interactive **ASCII ripples**, not reflective water. A packed 16-bit wave simulation drives glyph density and green/orange color in a local Departure Mono atlas. Cursor movement creates character wakes and clicks launch expanding rings. Pixel-art SVG icons, stepped letter entrances, cursor-radius title focus, scrolling reveals, side signals and varied transfer layouts give the page its pixel identity. All website corners are square; the native app keeps standard Windows radii. Motion respects reduced-motion preferences. There is no visible Pause motion button; system reduced motion disables animation and keeps headings sharp. A static ASCII fallback handles unavailable/lost WebGL; offscreen tabs suspend animation, render resolution adapts down on slow devices, and GPU output is capped at 30 fps. Fonts are local; there are no analytics, CDN libraries or backend services.

The title-only opening leads to the current 1.6.9 feature set. The feature page lists real source-implemented capabilities and clearly labelled experiments/roadmap items, without mock interfaces, generated telemetry or fake transfers. Build-command copying includes a manual-selection fallback. Source links point to [opngo/Rapid](https://github.com/opngo/Rapid), maintained by Opngo. No binary download or published release is invented. Departure Mono is hosted locally with its MIT license; there are no eyebrow headings or numbered feature labels.

Website checks: `python tools/validate-website.py` (uses Node only to syntax-check JS during development). Optional Chromium interaction checks: `python tools/validate-website.py --url http://localhost:3000/` with Playwright installed. Neither tool is required to serve the website.

The centered product title has no marketing hook. The feature page lists real source-implemented capabilities; it has no mock product interface, generated telemetry or simulated transfers. No published installer exists: installation links point to actual source-build instructions. Self-hosted font licenses are included in `assets/fonts/`.

## Headless CLI

Use rapid without opening a window. The shaded ASCII wordmark, logo-inspired ghost mascot and terminal progress bars sit on the **same `Rapid.Core` engine**, not a second downloader.

```powershell
dotnet run --project Rapid.Cli -- get "https://example.com/file.zip" -o ".\downloads"
dotnet run --project Rapid.Cli -- mirror "https://example.com/docs/" -o ".\offline-docs"
dotnet run --project Rapid.Cli -- discover "https://example.com/files/" --extensions pdf,zip --dry-run
```

CLI jobs are observable in the app using separate, per-session journals; they remain owned by the CLI and cannot be restarted/deleted by a second GUI worker. Ctrl+C pauses native file transfers; `resume SESSION` restores file sessions with the engine’s range/identity checks. Static-site mirroring rewrites saved HTML/CSS links; it is bounded, public/same-origin/robots-aware and cannot back up server databases, private content or JavaScript runtime data. Higher transfer speed is not promised merely because no GUI is rendering. **[Full commands and limits: clisyntax.md](clisyntax.md).**

## Run on Windows

Extract/copy this source folder to a local directory, open PowerShell here, and run:

```powershell
.\Run-Rapid.ps1
```

Requires the x64 .NET 10 SDK, Windows SDK 10.0.26100 and WinUI development prerequisites. The first build needs internet for NuGet restore. The launcher builds a self-contained x64 Release output into `artifacts/run/Release` and starts `Rapid.App.exe`. It does not install prerequisites, elevate, or change execution policy.

```powershell
.\Run-Rapid.ps1 -NoBuild
.\Run-Rapid.ps1 -Configuration Debug
```

If Windows blocks the downloaded script, inspect it before running `Unblock-File .\Run-Rapid.ps1`. Follow your organization's execution policy.

## Window not showing / tray and background settings

Version 0.1.2 adds visible startup errors, second-launch restoration, deferred optional startup integration, Explorer-restart tray recovery and a background-download start gate.

If an older copy is stuck in Task Manager, run `Recover-Rapid.ps1 -StopRunning` (explicit force-stop; settings are backed up), then rebuild with `Run-Rapid.ps1` or reinstall the newly built Setup EXE. Simply editing source does not update an installed app. See [recovery, tray, startup, speed limits and diagnostics](CHANGELOG.md).

## Windows Setup EXE

Install NSIS 3 once on your Windows development machine (in addition to .NET 10 and the WinUI/Windows SDK prerequisites):

```powershell
winget install --id NSIS.NSIS -e
```

Then open a new PowerShell 7 window in this source folder:

```powershell
pwsh -ExecutionPolicy Bypass -File .\Build-Installer.ps1
# Or build and immediately run Setup:
.\Build-Installer.ps1 -Install
```

Output: `artifacts/1.6.9.0/Rapid-1.6.9.0-win-x64-setup.unsigned.exe` (version follows the project). This is a normal NSIS Setup EXE, **not MSIX**. It installs per user to `%LOCALAPPDATA%\Programs\Rapid`, creates a Start-menu shortcut and provides an uninstaller in Windows Installed apps. .NET and Windows App SDK runtime files are bundled. No administrator rights or certificate import are required by Setup; device policy can still restrict execution.

Signing is optional with `-CertificateThumbprint $thumbprint`. Unsigned EXEs may show Windows publisher/SmartScreen warnings. The script does not suppress those protections. `-Install -Silent` runs Setup with `/S`.

Use `Install-Rapid.ps1 -PackagePath <path-to-setup.exe>` to run an already built installer. Close Rapid before upgrading. Uninstall preserves downloaded files and Rapid settings/history. If switching from MSIX, uninstall the old package first; formats use separate app data and no automatic migration is provided.

See [CHANGELOG.md](CHANGELOG.md) for implementation history and validation limitations. No MSI is produced; EXE is the selected installer format.

## Engine improvements

HTTP/2 with fallback, consistent identity encoding for ranged bytes, bounded/retried metadata probes, stricter range/length checks, fewer idle checkpoint writes and early termination for permanent local storage errors. No arbitrary connection-limit increase or guaranteed speedup. See [engine changes and actual test results](CHANGELOG.md).

## Features

- One Downloads surface; no visible Library/Transfers navigation or workspace tabs.
- A single native file-category dropdown beside sorting, with centered search; no category pills or green row status dots.
- Windows Shell file-association icons, including for downloads not yet saved. Unknown types use a generic file icon. No letter placeholders, file execution or thumbnail handlers.
- Shared Fluent typography, spacing and semantic theme resources. Native templated progress-fill control.
- Top-right Settings. Light/Dark/System themes and opaque/Mica/Mica Alt/Acrylic materials.
- Ctrl+V popup for URL, filename, destination, metadata when available, local drive space and now/later actions.
- Native in-process MonoTorrent engine for magnets, .torrent URLs and local torrent files. Real verified-piece maps, connected seeders/leechers, peer/trackers/files tabs, rarest-first/sequential/random picking and fast-resume caching. Uploads stop at download completion. Torrent connections are direct; manual proxy settings are refused.

## Build and checks

```powershell
dotnet build Rapid.slnx -c Release -p:Platform=x64 --disable-build-servers
dotnet run --project Rapid.Tests -c Release
python tools/validate-redesign.py
```

Prior 1.4.0 Linux checks: full engine suite 89 passed / 5 skipped (ffmpeg unavailable and Windows DPAPI), followed by 5/5 focused efficiency tests including the added partial-stall regression. Core builds cleanly; application C# semantic compilation against real WinUI references passes using temporary XAML field stubs (not a Windows XAML build). NSIS compiles with a dummy 1.4.0.0 payload. Full Windows app/installer builds, native rendering/accessibility/DPI checks, real high-latency throughput and public-swarm interoperability remain **unverified**.

## Naming and browser integration

Solution, projects, namespaces, resource names, app data folder, launcher, executable, protocol/extension identifiers and app assets are renamed to Rapid. Browser extensions must be reloaded/re-paired using this source version. Existing Stretto settings/download history are not automatically migrated to the new Rapid data folder. External public upstream URLs remain unchanged; publishing/updater infrastructure has not been provisioned for Rapid.

## Attribution

Rapid is a modified derivative of [Marek-Codex/Stretto-Download-Manager](https://github.com/Marek-Codex/Stretto-Download-Manager), Apache-2.0. Original copyright and attribution are preserved in LICENSE, NOTICE and THIRD-PARTY-NOTICES.md. Upstream references in legal notices are intentional, not stale product branding. See CHANGELOG.md for implementation references and outstanding Windows checks.

## 0.1.3 torrent engine and maintenance

See [the implementation checklist](docs/PLAN-0.1.3.md) for completed source work and outstanding Windows/live-network acceptance checks. Native torrents run in process with MonoTorrent 3.0.2; the UI remains WinUI 3, never Qt. The inspector opens from a row's context menu → Details. Connected peer counts are not tracker-wide swarm counts. Protocol/data byte and outstanding-block counters are real; packet counts are not available from the engine.

Settings → Torrents configures per-torrent download/upload caps, connection limits, DHT and default piece selection. In the inspector, changing selection order safely stops/restarts that session; it does not throw away verified data. Per-torrent caps are separate from the global HTTP/FTP speed cap. Public peer-discovery traffic, your IP address and downloaded/uploaded pieces are visible to network peers; this is not an anonymity tool. Automatic port forwarding is disabled.

Run the Setup EXE again (or Windows Installed apps → Modify) for install/update, repair or uninstall. Repair restores program files from that Setup's bundled payload without resetting preferences. It does not fetch a new release. No online update channel is configured. Uninstall keeps settings and resume metadata unless you explicitly select permanent app-data deletion and confirm it. That option removes the entire `%LOCALAPPDATA%\Rapid` directory, including any downloaded files you manually saved there; other download folders are untouched. Silent deletion requires the explicit `/DELETESETTINGS` uninstaller flag.

Validation commands:

```powershell
dotnet build .\Rapid.Core\Rapid.Core.csproj
dotnet run --project .\Rapid.Tests -- --torrents
dotnet run --project .\Rapid.Tests -- --reliability
python .\tools\validate-redesign.py
```

### Add a local torrent

Drop one or more `.torrent` files onto Rapid, or use the plus dropdown → Open torrent file. A native window lets you check files, choose the output folder and piece order, then Download or Add for later. Cancelling does not add it. Selections are persisted and applied as real engine priorities. The row's size/progress represents selected data; shared boundary pieces can contain bytes from adjacent unselected files. Completed selections have no row-fill background.

## 1.6.9 preferences

Keyboard actions are configured and documented only in Settings → Keyboard. Bindings support reassignment, disabling, conflict checking and restoring defaults. Standard text-editing and button behavior is preserved.

Settings → Appearance provides density, progress tint strength, remembered window dimensions, material/theme and native Acrylic tint/luminosity controls. Saving updates the main window; reopen other utility windows to pick up new material settings. Appearance defaults can be restored without resetting download history.

Acrylic requires Windows Transparency effects and suitable system support. Windows can replace it with a solid surface in battery saver, remote sessions, inactive windows or under policy. This build uses a native DesktopAcrylicController with explicit opacity controls and a solid fallback; visual verification on Windows remains outstanding.

Preference tests: `dotnet run --project .\Rapid.Tests -- --preferences`.

### Latest compact UI follow-up

Version 1.6.9 source now includes bounded compact rows, a speed-only column, selection-aware toolbar pause, labeled Settings navigation, narrow-window expandable search, torrent-only inspector pages with a larger responsive map, and a native site-video options step (quality/source container/codec). Exact source sizes appear when reported; unknown sizes are not fabricated. Magnets can be pasted into the ordinary Plus dialog or reached from its dropdown. See CHANGELOG.md for validation and remaining Windows runtime checks.

## 1.6.9 transfer efficiency

HTTP downloads batch short socket/TLS reads into the existing pooled buffer before disk writes, use a 4 MiB initial HTTP/2 receive window and avoid limiter-lock overhead when unlimited. Range validation, safe resume, adaptive concurrency, host cooldowns and configured speed limits remain in place. A synthetic fragmented-read test reduces write submissions from 1,025 to 33 with identical bytes; this is not a promised internet speedup. Source server, latency, network and disk still determine actual throughput.

Run focused checks: `dotnet run --project Rapid.Tests -- --efficiency`.

## Table customization and history

**Settings → Appearance** offers a 30 px Compressed density, row text size, hex accent/progress and text colors (`System` or `#RRGGBB`), neutral alternating background-shade strength, file icons and added-date format. Customize column visibility, order and widths; Name is always present and stretches. Minimal/detailed presets are included. Progress is no longer a column; Date replaces it by default. High contrast retains Windows colors. Many visible columns require a wider window.

Open a download’s **Details → History** for progress, reported download speed, torrent payload upload rate and logical committed-byte write rate. Select 1/5/15 minutes or session, hover for timestamps and values, or copy visible history as CSV. Sampling begins when Details opens and is kept in memory for at most one hour; reopening starts a new session. Physical disk I/O is not instrumented and appears unavailable. Logical writes are not physical disk writes and are not available for torrent/external-video engines. Blank CSV values mean unavailable, not zero.

Focused regression checks: `dotnet run --project Rapid.Tests -- --customization`. Full-suite repeat: 94 passed / 5 skipped; earlier timing-sensitive adaptive-connection assertions were intermittent. Windows visual/runtime checks are still required.

### Native table corrections

Alternating row backgrounds now use translucent white in dark mode and black in light mode, shading the existing backdrop rather than using the accent color. Accent remains available for progress fills. High contrast suppresses custom striping. Search and Close Search explicitly use 4 px native corners, independent of the square-corner website design. Rebuild the Windows app to see native changes; editing source does not replace an already installed binary.

## Right-drag selection and hiding downloads

Hold the right mouse button and drag across download rows to draw a selection box. Rows intersecting the box are selected; dragging near the list’s top or bottom auto-scrolls. Release to open the native actions menu for the selection: pause/resume, copy links, move to queue, remove and hide/unhide as applicable. A regular right-click and keyboard context menu remain available.

**Hide from list** is reversible: it does not pause transfers, delete files or remove download records. Use the notice’s Undo action, or **right-click the download list → Show hidden downloads**, select the hidden rows and choose **Unhide**. The Show hidden toggle includes hidden downloads alongside ordinary rows; turn it off to conceal them again. Hidden flags persist across restarts, while the temporary Show hidden view resets on launch. This is a display preference, not a security/privacy boundary. File deletion still uses the existing confirmation and separately unchecked permanent-delete option.

Validation: selection geometry and hide/persistence regression tests run with `dotnet run --project Rapid.Tests -- --selection`. Native pointer capture, hit-testing, auto-scroll and menu placement need a Windows build/runtime check; Linux C# semantic/source checks do not validate XAML interaction.

### Search material and window deactivation

The search field now reveals the selected native window backdrop even while focused, without an opaque input fill hiding the Acrylic/Mica underneath. High contrast keeps an opaque system input surface. Acrylic and Mica controllers receive an explicit app theme and matching fallback color, including when the window loses focus. Windows may still disable transparency or use a solid inactive fallback; Rapid does not fake an active window or bypass system policy. Select **Settings → Appearance → Window material → Acrylic** for Acrylic. Windows runtime verification is still required after rebuilding.

### Toolbar hover, icons and compressed spacing

Main toolbar AppBarButtons now use a full-bounds 36 px icon template instead of clipping the standard taller compact template. Explorer file icons are uniformly fitted from their full 32 px bitmap canvas into density-specific 20/24/28 px slots. Row container height, hover/selection bounds and content height use the same density metrics: Compressed 30 px, Compact 40 px, Comfortable 48 px and Spacious 60 px. Group padding and collapsed-header gaps are zero; density changes reapply to current and recycled containers. Windows visual/DPI verification remains required after rebuilding.

Table striping uses a strict repeating translucent pattern over the selected native material. Rows now alternate transparent and a subtle neutral overlay; the native material remains visible. Sort/filter/recycling refresh parity. Hover/selection remains a separate overlay. Appearance stripe strength adjusts contrast; zero disables striping.

## 1.6.9 Details and presentation efficiency

Details now uses a native left sidebar, with General, History and Activity for every download and additional torrent-only pages. General displays the real Windows file-association icon, retained transfer properties, precise sizes/paths/timestamps, async disk metadata and explicit file/folder actions. Activity shows useful transfer values even when completed. Missing files, unavailable historical speeds and unrecorded timestamps are described honestly. Checksum calculation still requires an explicit click.

Only the selected page is loaded. Hidden pages do not render graphs or rebuild maps; idle data does not redraw each second. Torrent pieces reuse existing visuals. Graph resize messages are coalesced, inspector event handlers detach on unload, and file metadata reads run off the UI thread. Main refresh cadence is 500 ms foreground / 1 s inactive / 2 s hidden or minimized, with independent 10-second maintenance. This reduces unnecessary UI work without changing transfer-engine throughput limits. No measured performance uplift is claimed until Windows profiling.

Validation: 46 focused tests pass; portable UI/website checks pass; WinUI-reference C# semantic check has zero errors. Linux cannot run the Windows XAML compiler. Rebuild and test window movement, minimize/restore, Details navigation and CPU usage on Windows with ` .\Run-Rapid.ps1 `.

### Window contrast correction (1.6.9)

Custom Acrylic/Mica now use an independently owned explicit-theme configuration rather than sharing XAML's mutable configuration. A theme-matched root tint protects active-window text from opposite-theme material; inactive/solid windows use an opaque matching background. Active material remains partially visible. Main and utility windows share this policy, with system colors in high contrast. The initial default Mica is removed to avoid an unthemed startup surface. Ten customization tests and source/semantic checks pass; Windows visual verification remains outstanding.

## 1.6.9 material update

Choose **Settings → Appearance → Window material → Dark Acrylic** for explicitly dark controls and a strongly tinted native Acrylic background. Standard Acrylic remains adjustable. Alternating rows no longer paint opaque rectangles: transparent/subtle neutral overlays let the material show through both rows. Active Acrylic uses a lighter root guard. Native inactive/high-contrast/system fallback may still be solid.

Mica now has explicit active tint/luminosity as well as its explicit theme and matching inactive fallback, addressing the focused-white/unfocused-normal mismatch. This applies to main and utility windows. Windows visual verification is still needed; no runtime fix is claimed from portable checks alone.

### Icon artwork

The latest supplied metallic artwork is preserved in `Rapid.App/Assets/rapid-icon-source.png`. Regenerate the app/website PNG (removing its charcoal matte in processed assets), multi-size Windows ICO and existing extension icons with `python tools/build-icon.py` (Pillow required). Existing application/installer icon references use these assets; rebuild to apply. Windows may retain a cached icon for an existing shortcut.

## Additional reference features (1.6.9)

Reference features are organized in the labeled Settings sidebar: YouTube & audio, arXiv, GitHub & Hugging Face, Command line & storage, and Components & about. Existing download/network/system controls remain in their original sections rather than being duplicated.

- **YouTube/site video:** default maximum height, preferred codec, audio conversion quality, explicit Netscape cookies.txt import, embed metadata and embed chapters. Explicit source format selections override defaults. Embedding requires ffmpeg and starts disabled to preserve existing installs; audio quality affects conversion, not lossless stream copies. Cookie files remain at the user-selected path and are managed/read/written by yt-dlp; they may grant account access.
- **arXiv:** optional paper-ID/abs/pdf parsing, actual paper-title lookup, PDF/source/BibTeX tasks and per-draft companion checkboxes. Metadata/source availability depends on arXiv. Parsing is off until enabled.
- **GitHub/Hugging Face:** optional trusted HTTPS mirror lists; public GitHub release assets use prefix mirrors, Hugging Face uses path-preserving mirror roots. Enter your own trusted services—none are bundled. Mirrors see public URLs and can substitute contents; verify publisher checksums. Authenticated/query-bearing downloads bypass mirrors. Latency is a bounded manual origin probe, not a speed benchmark.
- **Download behavior:** configurable minimum redistributed piece size, completion sound, notification style and taskbar-progress visibility. Existing concurrency/adaptive connection/speed/timestamp/HLS settings were retained.
- **Runtime maintenance:** browse/reset the private tool folder, inspect actual installed versions and remove only Rapid-managed copies. Install/update retains publisher checksum verification. Save a changed folder before installing into it; existing tools are not moved.
- **Portable mode:** schedule a restart-bound storage migration; source remains and an existing destination is backed up. Quit every instance before restarting. Download payloads do not move; Windows-protected sign-ins are not guaranteed portable to another PC. Protect the data folder. Maintenance actions are explicit and are not undone by Cancel.
- **CLI:** the headless `Rapid.Cli` executable uses the same `Rapid.Core` engine without opening a GUI: `rapid get URL`, `rapid mirror URL`, `rapid discover URL`, `rapid resume SESSION`, `rapid list`, `rapid watch SESSION`. CLI jobs appear as read-only live rows in the app; it does not start duplicate workers. Settings can install the bundled command on your user PATH. See [clisyntax.md](clisyntax.md) for build instructions, progress/cancellation, website limits, session ownership and the separately retained legacy GUI-control adapter. Less rendering overhead does not guarantee higher throughput.

New feature tests: `dotnet run --project Rapid.Tests -- --feature-settings` (11 passed). Full Windows runtime checks and real public-service interoperability remain outstanding. The full engine run had one timing-sensitive plateau-revisit failure; all 17 connection-policy tests passed on isolated rerun. See CHANGELOG for exact results.

## Settings layout, contextual conversions and MP3 downloads

Settings now follows the reference's labeled left navigation, compact icon-led rows, concurrency/connection sliders and native collapsible sections. Downloads opens with transfer performance; Network retains reliability/proxy controls. Separate pages prevent media, mirrors and storage controls from overloading Components. The content stretches with the resizable utility window.

**Plus → YouTube / page → MP3** creates an actual audio-extraction download (or parks it for later). Requires yt-dlp and ffmpeg; uses the audio/cookie settings and persists MP3 intent across restart. The final filename/size comes from the postprocessor. Only one video is requested; no playlist is silently expanded. Use only for content you are authorized to save.

**Convert to** is based on the completed file type: video/audio extraction and remux targets; audio MP3/M4A/FLAC/WAV/Opus; image PNG/JPEG/WebP/BMP/TIFF; document/text ZIP/GZip compression; .gz decompression. Image conversion exports one frame, JPEG has no alpha, and lossless output does not recover source quality. Media/image conversion requires an ffmpeg build with the selected codecs. Native ZIP/GZip does not require external tools. Sources are retained and outputs get unique names.

**Show hidden downloads is not in Plus.** Right-click a row or the empty list to toggle hidden rows, then Unhide. Undo still works immediately after hiding.

Validation: feature suite 16/16, selection 4/4, release regressions 20/20 and zero C# semantic errors. Windows visual/accessibility checks and live YouTube/codec validation remain outstanding.

## Capture window and shortcut recording (1.6.9)

The capture form now shows a large Windows file-association icon and a summary of filename, type/category, reported size/exact bytes, source/protocol, content type, connection maximum and overwrite behavior. Destination and free-space hints remain. Unknown metadata is labeled, not invented. Footer buttons and input controls have explicit 4 px native-style rounding; summary space is reserved before asynchronous metadata arrives.

In **Settings → Keyboard**, use **Record** and press the desired combination instead of typing shortcut syntax. The binding display is read-only. Escape cancels recording, Tab/focus loss ends it, Disable clears it, and Restore defaults resets all bindings. Conflict checks still block Save until resolved; edits apply only on Save. Five preference/recorder tests and twenty release regressions pass; Windows visual/focus/DPI checks remain outstanding.

### High-DPI app icon (1.6.9)

The latest supplied metallic logo replaces the earlier folder/r branding. The exact original is retained as `rapid-icon-source.png`; generation now removes the charcoal matte with a soft alpha transition, per the latest background-free correction. `tools/build-icon.py` generates a 1024px PNG and 13 native Windows ICO rasters directly from the normalized master, with smaller optical padding and mild small-size sharpening. Main and utility title-bar icons use 20 DIP instead of 16 DIP. Windows chooses taskbar dimensions; the artwork occupies more of that area, not a larger OS taskbar slot. Rebuild to update the executable/window icons. If a pinned shortcut retains the previous icon, unpin/re-pin the rebuilt app. Windows DPI/taskbar rendering remains to be checked.

## Expanded Details and roadmap

Details separates **History** (measured charts) from **Activity** (transfer facts, pause/resume and the latest 128 session events). **Network** shows metadata actually observed by HTTP transfers, with no request triggered by opening the page. Set a persisted per-download KiB/s cap for native HTTP/FTP; the global limit still applies. Zero removes only the file cap. External video/stream engines are unsupported here; torrent controls remain in torrent settings.

**Integrity** calculates a completed non-torrent file's checksum on explicit request, supports cancellation, and compares an optional pasted publisher checksum. SHA-256/SHA-512 are preferred; MD5/SHA-1 are legacy corruption checks. This is not torrent rechecking or malware scanning. **Copy redacted diagnostics** omits URLs, paths, filenames, origin and raw error/header values; the on-screen Network page can still show the observed origin. Session events/HTTP observations are not persisted.

See the [competitor cross-reference and prioritized roadmap](docs/ROADMAP.md) for implemented versus deferred work, dependencies, acceptance tests and current validation limitations. This source update has two outstanding adaptive connection-policy timing-test failures and has not been Windows runtime validated.

## Experimental and browser-engine stages

**Settings → Experimental** (lab icon) contains the existing adaptive connection-tuning preference. Native HTTP segmentation and pooled transport already existed; adaptive tuning probes connection counts while fixed mode uses the configured ceiling. Neither mode guarantees a speed multiplier. **Details → Segments** displays real session range/committed-byte observations and sampled connection counts; unavailable snapshots are labeled rather than fabricated. Completed/paused downloads retain the last snapshot, not a live socket claim.

**About** is its own final Settings section: **By Opngo**, linked to [github.com/opngo](https://github.com/opngo). Optional tool management remains under **Components**.

Browser **Download All links/images**, detected **m3u8** handoff, yt-dlp supported sites and named-queue scheduling already exist. See [the staged implementation checklist](docs/BROWSER-ENGINE-STAGES.md) for the full requested expansion. Stages 1 and bounded static discovery are source-implemented; initial review-only scheduled grabber projects are now source-implemented too; simultaneous mirrors and arbitrary-application capture are **not implemented**; bounded selective remote ZIP is now experimental. Browser playlists require compatible accessible media and optional ffmpeg; DRM is unsupported.

## Site Explorer / HTML spider and experimental video buttons

Choose **Plus → Site Explorer / HTML spider** for explicitly started, bounded static link discovery. Set a start URL, extensions, maximum pages and depth; select discovered files and review them in the usual batch dialog before adding downloads to the configured destination. It stays within the start origin/directory, applies robots path rules and request delays, rejects redirects/private-network targets, and never runs page scripts or imports login cookies. This is not a complete offline-site copier.

In the browser extension's **Options → Experimental video overlay**, enable buttons on ordinary top-level page videos, then reload the page. Off by default. Buttons require a matching observed media request in that same tab and respect capture disable/site exclusions. For blob-backed m3u8 playback use the detected-media popup; the overlay does not guess which playlist is playing. No DRM bypass. Browser visual, iframe/fullscreen and native Windows acceptance remain outstanding.

Simultaneous mirrors remain a future stage. Selective remote ZIP now has a bounded experimental implementation described below. Review-only scheduled grabber projects are now available as described below. Exact budgets, current tests and remaining work are tracked in [BROWSER-ENGINE-STAGES.md](docs/BROWSER-ENGINE-STAGES.md).

## Scheduled grabber projects

Open **Plus → Scheduled grabber projects** to save discovery settings and enable a once-only or periodic schedule. Use explicit-offset ISO timestamps; repeat intervals are fixed elapsed minutes, not daily DST rules. Rapid must remain running. A stop-after deadline cancels active discovery and prevents later runs; Stop discovery cancels the currently active project. Missed intervals coalesce into one run.

Schedules only discover links. Refresh results, select links and review the normal batch dialog before downloading to your configured destination. Pending/reviewed URL sets are bounded and saved in `grabber-projects.json`; URL query strings are stored, so avoid private signed/token links. Reviewed URLs are deduplicated, but changed content at the same URL is not synchronized. No automatic file deletion or background system service is added.

See [project operating semantics and tests](docs/BROWSER-ENGINE-STAGES.md) for recovery, storage limits and remaining Windows acceptance. Parallel-source mirrors and arbitrary-application interception remain unimplemented, not exposed as working switches.

## Drag files out of Rapid

Left-drag completed download rows into Explorer, a browser upload drop zone or another app accepting Windows storage items. Multiple selected completed files are supported (up to 256 distinct paths); completed recorded folders can be dragged too, though many upload targets only accept individual files. Default mode requests move normally and copy with Ctrl; fixed Copy or Move modes are configurable under Settings → Appearance → File drag-out. The target decides the accepted action; dropping into a web page does not bypass its upload rules or submit a form automatically.

Only existing, recorded completed outputs are exported. Incomplete, missing or mixed invalid selections cancel the drag rather than silently omitting items. Right-drag marquee selection stays unchanged. Dropping Rapid's own outgoing files back onto Rapid is ignored rather than re-importing torrents. Rapid never deletes a source in response to drag completion; Explorer/another move-capable target performs any move. After an external move, Rapid's recorded path remains the old path and can appear missing; automatic external-move path tracking is not implemented.

Native Explorer copy/move, browser upload, multi-file/folder and drag cancellation acceptance still require Windows testing. Core export-policy tests and WinUI-reference C# semantic checks pass; Linux cannot execute the full Windows XAML compiler.

## Working experiments: selective ZIP explorer and overlay efficiency

**Plus → ZIP explorer (experimental)** opens a local archive or inspects a compatible remote public HTTPS ZIP, lists files and downloads/extracts only your selected entries to a newly named folder under a chosen destination. Nothing is auto-executed or overwritten. Cancellation/failure removes the temporary extraction folder; successful output is published after selected entries pass expanded-length and CRC checks. CRC detects corruption, not publisher authenticity.

Limits: 2 GiB archive, 8 MiB central directory, 10,000 entries, 1 GiB total declared expanded content, 200:1 maximum ratio and bounded paths. Standard stored/Deflate ZIP only; ZIP64, split/encrypted archives, links, unsafe Windows paths, case collisions and conflicting files/directories are refused. Destination paths containing junctions/symlinks are rejected. These are defensive checks, not protection against another process actively tampering with the extraction directory. Remote mode is bounded selective range downloading, not a general ZIP compatibility guarantee; see its requirements below. Archive content can still be malicious; do not run files from untrusted publishers.

The opt-in browser video overlay is now event-driven rather than polling once per second. Layout events coalesce to one animation-frame update; candidate video scans refresh on relevant DOM/visibility changes, hidden tabs schedule no layout work, and pagehide/pageshow plus live enable/disable are handled. This removes the repeating timer; no measured CPU/battery improvement is claimed. Fullscreen/iframe and real-browser visual acceptance remain incomplete.

Current checks: ZIP 7/7, projects 10/10, inspector 9/9, release regressions 20/20 and adaptive connection policy 17/17 on this run. Browser media/capture/popup/overlay authorization/lifecycle tests and portable UI/website checks pass. C# semantic compilation passes; Linux cannot execute the Windows XAML compiler. Previously intermittent adaptive timing failures are not considered conclusively fixed by one green run. Version stays 1.6.9, source only.

## Table selection, sorting and refresh behavior

Click a row to select/highlight it. Clicking elsewhere in the main UI clears the selection; toolbar actions first receive the selected rows, then the pointer-release handling schedules selection clearing. Right-drag marquee selection and dragging completed files out remain supported. Merely moving the pointer out of the table does not clear selection.

Sort menu choices now actually order the table. Click **Name**, **Size**, **Date** or **Type** headers to toggle direction, with an arrow indicating the active direction. Newest/oldest use **date added**, matching the Date column; sizes are numeric bytes, not formatted text. Unknown sizes follow known sizes for both smallest/largest ordering. Equal keys have a deterministic ID tie-break. Filtering and sorting compose, and reported-size/name changes can reorder rows while retaining model identity.

Search rebuilds are debounced by 140 ms; row stripe painting uses an indexed lookup rather than rescanning all rows for each realized row. This is a source-level reduction in redundant work, not a measured performance claim. Native Windows click/toolbar/selection/drag and accessibility acceptance remains outstanding. Core ordering 5/5, selection 4/4, feature settings 16/16 and release 20/20 pass.

## 1.6.9 website update

Version metadata is now **1.6.9**, with Windows identity **1.6.9.0** and matching browser-extension manifests. The website removes the Pause motion control. On fine-pointer desktops, titles softly blur and letters sharpen within a feathered cursor radius, then ease back when the cursor leaves. Touch/coarse pointers, no-JavaScript fallback and reduced-motion users retain sharp readable titles; screen-reader heading labels remain intact.

The current feature page uses editorial capability lists instead of simulated interfaces: sticky transfer headings, staggered browser/media descriptions, a workspace ledger, expandable implementation boundaries and a typographic source-build closing. Scroll reveals, a drifting text ribbon, chapter navigation, cursor-focus titles and the decorative ASCII background provide motion without pretending to run downloads. Reduced-motion and keyboard-accessible native details are supported.

Validation: current static checks and browser checks at 360/390/600/768/1100/1440 px cover overflow, keyboard expansion, chapter navigation, cursor-focus titles, reduced motion and WebGL context recovery. No new Windows binary/installer was built.

## Custom dark installer

The NSIS Setup source now includes a dark palette and a custom rapid pixel-stream/folder sidebar plus matching header. Existing repair, update, uninstall and explicit app-data deletion choices are retained. Artwork and regeneration instructions are in `installer/assets/`; the artwork preview is not a screenshot of a Windows-tested installer. Standard Windows confirmation dialogs remain OS-styled. MakeNSIS successfully compiled setup/uninstall with a dummy payload; no actual release installer was built. Windows DPI, contrast, keyboard and maintenance acceptance remains required.

## Selection, progress and History appearance

**Settings → Appearance → Selection, progress and history** controls selection yellow/opacity, progress start/end colors and color-ramp mode, corner radius, graph line colors, thickness, latest-point diameter and rounded/straight curve rendering. All eight color choices pair editable `#RRGGBB` input with a native WinUI ColorPicker swatch button. Invalid input retains the prior color; accent/text retain a System option. The picker edits the draft only: Use color accepts it into the field, Cancel/dismiss discards picker changes, and Settings Save commits the draft. Save updates the main table; reopen Details for new graph preferences. Table radius defaults to **4 DIP** and affects only rows/progress; ordinary controls remain at 4 DIP, while column-label hover backplates and confirmation-window buttons now use an explicit 6 DIP. Menus/flyouts/dialogs retain 8 DIP. Legacy zero defaults migrate once. Table-only square styling remains an explicit option.

The active row fill moves from **red at 0% to green at 100%** by default. This changes the current fill color with completion, not an always-visible red/green rainbow. Completed rows still hide progress fill. Verified torrent-piece positions remain measured rather than generated.

**Details → History → Transfer overview** overlays download, available torrent upload and logical-write rates on one shared bytes/s scale, with a colored latest-value legend, grid, rounded curves and outlined sample dots. Logical writes are dashed to distinguish overlap. Single progress points are inset and visible; once-per-visible-second sampling preserves plateaus. Time spans start at observed history, not several blank minutes before opening. Curves are visual interpolation only: they do not add measurements or change CSV samples.

**Physical disk read/write is not instrumented.** Those metric selections show unavailable, not simulated zeroes. Logical writes are committed-byte deltas for supported native file transfers, not physical disk throughput. Upload is available for native torrents only when reported; external-engine logical writes are unavailable. Completed downloads do not gain invented pre-completion speed history. Settings and graph changes still require native Windows/DPI/high-contrast visual acceptance.

## Metallic logo update

The uploaded `form-heat-4096x4096.png` is now rapid’s logo source, preserved byte-for-byte. App/window/ICO, website and browser-extension images have been regenerated. Installer header/sidebar artwork now incorporates the new logo, and setup/uninstaller icon references use the regenerated ICO. The latest correction removes the charcoal background and enclosed dark cutouts from processed assets; the original upload remains unchanged. Version remains 1.6.9; rebuild the Windows app/installer and reload installed extensions to apply. Windows shell caches may require recreating pinned shortcuts. Small-size Windows/DPI appearance remains runtime-unverified.

Logo correction: `rapid-icon-transparent.png` is the full-resolution background-free artwork; `rapid-icon.png` is the 1024px transparent master. App/website/extension icons and installer artwork have been regenerated from this transparent version.

## Native collapsible navigation and drag preferences

Settings now uses WinUI NavigationView like the file Details inspector, with a native pane-toggle button and responsive collapse/overlay behavior. Settings and Details pane backgrounds are transparent over the same window material rather than separately tinted. The Experimental flask is a vector PathIcon, not a potentially missing font character. Text labels remain visible when expanded, with accessible names and tooltips when collapsed. These fixes still require Windows narrow-window, keyboard, theme and DPI acceptance.

**Settings → Appearance → File drag-out** offers **Always copy**, **Always move**, or **Move; Ctrl-drag copies** (default). Only completed existing recorded outputs can be dragged. rapid disables ListView container lifting and uses a transparent 1px drag visual with the short Copy/Move data title. The selected rows stay in place; only the native operation badge follows the pointer, not the row, filename or logo. A target controls its own operation badge/caption and may still show file details. Hybrid mode permits native Ctrl changes where supported; fixed modes restrict permitted operations. Some upload targets only accept copy, so use Copy or Ctrl when required.

The destination performs any move; rapid never deletes source files in a drag-completion handler. External moves still do not update recorded file paths. Policy tests 3/3, preferences 5/5 and release regressions 20/20 pass, along with source/website checks and WinUI-reference semantic compilation. Actual Explorer/browser/native drag and navigation behavior remains Windows-unverified.


## Selective remote ZIP experiment and fuller mobile website

In **Plus → ZIP explorer**, enter a direct public HTTPS ZIP URL, choose **Inspect remote ZIP**, select entries, choose a destination, then **Download / extract selected**. Local ZIP files still work.

Remote mode requires exact `206`/`Content-Range` responses, unencoded bodies and a strong stable ETag. Subsequent reads use `If-Match` and revalidate length/ETag. No fallback to a full download, no redirects, authentication, cookies or proxy; DNS is checked and connections pinned to public addresses. Inspection reads archive metadata, not just selected payload; 64 KiB cache/range reads may include nearby bytes. Small archives may effectively be read in full. Savings depend on archive layout and selection.

Limits: 16 MiB inspection and 256 MiB extraction network budgets per operation, at most 8192 range requests, 30-second body/request deadlines (client headers timeout 15 seconds), plus existing 2 GiB archive, 1 GiB declared expanded content, 10,000-entry and 200:1 ratio limits. ZIP64, split/encrypted archives and non-stored/non-Deflate methods are rejected. No cached full archive is written. Existing path, CRC, temporary staging and no-overwrite rules apply. CRC detects corruption, not malicious publishers. The lab tool is separate from transfer queues, global/per-file bandwidth caps, configured proxies and resume/persistence; cancel explicitly if necessary.

The website now includes three source-implemented experiments and six roadmap directions with real content filters, requirements and engineering gates. Mobile has wrapping chapter navigation, 44px lab/detail targets, tighter compositions and lower background intensity. No mockups or simulated transfers.

Validation: remote ZIP 6/6, local ZIP 7/7, site discovery 8/8, release regressions 20 passed / 2 skipped (ffmpeg absent, Windows DPAPI); source checks and WinUI-reference semantic compilation pass (reference-version warnings remain). Responsive/browser checks cover eight widths from 320–1920px, unclipped heading words, keyboard details, roadmap filtering, reduced motion and chapter/title behavior. Native Windows UI and real public-server compatibility remain unvalidated; Linux full app build is blocked at XAML compiler exit 126. Source 1.6.9 only, no binary or installer produced.


## XAML compiler exit 1 during installer builds

Use PowerShell 7 (`pwsh`, not `powershell`, which starts Windows PowerShell 5.1):

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1 -Clean
```

The source fixes an invalid resource layout in `Rapid.App/App.xaml`: `ResourceDictionary.MergedDictionaries` must precede the ordinary resource entries, not sit between them. The portable validator now rejects property elements interleaved with collection content.

`-Clean` removes only `Rapid.App`/`Rapid.Core`/`Rapid.Setup` generated `bin` and `obj` directories before rebuilding. It does not remove downloads, app settings, NuGet packages or installer artifacts. `Run-Rapid.ps1 -Clean` is also supported; do not combine it with `-NoBuild`.

Build and installer scripts now save timestamped text and MSBuild binary logs in `artifacts/build-logs`. If the XAML compiler exits nonzero, fresh `output.json` reports are copied there and printed (bounded console excerpt). Stale reports are ignored. A missing report can indicate a compiler startup/crash failure; MSB3073 by itself does not identify the cause. Review logs for private local paths/properties before sharing; first share the relevant XAML error text rather than an unreviewed binary log.

Portable checks validate XAML ordering and exercise diagnostic reporting, fresh/stale/success handling and scoped cleanup through fixture processes. They do not prove the Windows XAML compiler or installer succeeds; retry on Windows with the corrected source.


## Distinct Settings icons

All 16 Settings navigation pages and page headings use distinct local Microsoft Fluent vector artwork, including separate icons for YouTube/audio, arXiv, mirrors and command-line/storage. Each of the 122 option/shortcut labels and 10 column settings has explicitly mapped artwork rather than a keyword-selected shared gear. Full-width rows and component rows retain their icons. Existing controls, Save/Cancel, shortcuts and native collapsible navigation remain unchanged.

The 148 artwork mappings are in `tools/settings-icons.json`; original SVGs are in `Rapid.App/Assets/SettingsIcons/`. Regenerate native path data with `python tools/build-settings-icons.py`; check exact coverage, duplicate names/geometry, deterministic output and accessibility hooks with `python tools/validate-settings-icons.py`. Runtime uses fresh native PathIcons, inherited theme colors and no icon font/network dependency. Decorative icons are excluded from the accessibility tree; text names, navigation labels and tooltips remain.

Microsoft Fluent System Icons 1.1.348 is MIT-licensed; upstream attribution and full license are retained in `THIRD-PARTY-NOTICES.md` and `third-party-licenses/Fluent-System-Icons-LICENSE.txt`, including installer notice copying. Source/coverage checks and WinUI-reference C# semantic compilation pass. Native Windows DPI/theme/high-contrast, keyboard and visual acceptance still need testing; Linux cannot execute the Windows XAML compiler. Rebuild with `pwsh -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1 -Clean` to apply. Source version remains 1.6.2.


## Modern Setup EXE

The default installer is now a self-contained **WPF setup window**, not the stock NSIS Next/Back wizard. It uses a custom dark frame, large typography, a simple install/update/repair/uninstall selector, real activity states and an explicit Open rapid finish action. NSIS remains the private file/registration engine; no simulated progress or browser runtime is used.

Build using `pwsh -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1 -Clean`. `Rapid.Setup/` is included in the solution and clean rebuild scope. Packaging builds a separate payload-free maintenance host before embedding the NSIS engine in the public host, and retains the added WPF runtime notices. The resulting EXE is larger than a bare NSIS wizard because .NET/WPF are included.

Installed apps maintenance opens the modern interface; settings and downloads outside the program folder remain protected by default. Entire app-data deletion stays explicit with confirmation. Silent downloaded setup remains supported; installed interactive Setup.exe rejects silent operation in favor of the downloaded setup or registered quiet uninstaller, avoiding premature success on self-relocation. See [installer operating details and validation limits](installer/README.md).

Validation: modern WPF XAML/C# compiles with zero warnings/errors; a compressed single-file host with inert engine fixture publishes; NSIS modern-mode fixture compiles; setup policy tests 5/5, PowerShell/structural checks pass. Actual app payload packaging and Windows install/update/repair/uninstall, DPI/theme/keyboard/signing acceptance remain untested in this Linux workspace. Source 1.6.9 only; no distributable added.


## Fluent corner-radius fix and checksum manifest experiment

Native controls/backplates now stay at **4 DIP**, and menus, flyouts and dialogs at **8 DIP**, following [Microsoft’s Windows geometry guidance](https://learn.microsoft.com/en-us/windows/apps/design/style/rounded-corner). The table corner preference no longer overwrites global control/overlay resources. Setup buttons use 4 DIP too. Settings migration 7 repairs the old persisted zero default once; later explicit table-only square choices remain possible without flattening buttons, hover states or dropdowns. The renamed **Table corner radius** setting affects rows/progress only, defaults to 4, and no longer controls shared UI geometry. The website keeps its separate editorial styling.

New experimental workflow: a completed non-torrent download’s **Details → Integrity → Import checksum list (experimental)** opens a local GNU/BSD manifest and fills the expected digest for the file’s exact on-disk basename (Windows case-insensitive match). It does **not** hash immediately, persist the digest, verify a signature, authenticate the publisher, scan for malware or open paths listed in the manifest. Choose **Calculate / verify** explicitly afterward. See [formats and limits](docs/CHECKSUM-MANIFESTS.md). Settings → Experimental explains the workflow; the website now shows four implemented experiments and five roadmap directions.

Checks: manifest import 6/6, transfer visuals/migration 5/5, preferences 5/5 and release regressions 20 passed / 2 tool/platform skips. Source/icon coverage and WinUI-reference semantic compilation pass. Native Windows picker, actual hover/dropdown/theme/DPI and installation acceptance remain pending. Version remains 1.6.9; source only.


## Current logo and README badges

The supplied `form-heat-2048x2048.png` is the current icon source, preserved byte-for-byte at `Rapid.App/Assets/rapid-icon-source.png`. Its existing alpha channel is preserved exactly in `rapid-icon-transparent.png`; no black background is added and no dark metallic shading is removed. The 1024px master is optically inset and used by README/app/setup/website; native ICO frames and both extension icon sets are regenerated from it. The previous 4096px upload is retained separately as `rapid-icon-source-4096-previous.png`.

Regenerate with `python tools/build-icon.py` and `python tools/build-installer-art.py`. README badges are local SVGs in `docs/badges/`, generated with `python tools/build-readme-badges.py`: version 1.6.9, Windows x64, .NET 10, Apache-2.0 and source-only status. They are factual labels, not claims of CI/Windows runtime validation; no badge-service network requests or invented download/build counts are used. Rebuild app/setup and reload extensions to apply updated packaged icons. Windows may cache existing shortcut/taskbar icons.


## Subtle alternating rows

Default row striping is now **2%** neutral opacity instead of 4%, keeping adjacent rows closer in tone without dimming text or changing selection, hover or progress colors. The previous default migrates once; explicit custom strengths and disabled striping remain intact. Adjust **Settings → Appearance → Alternating background shades** (0 disables it). Reset and invalid-input fallback also use 2%. High-contrast mode still suppresses custom stripes. Customization 12/12 and visual/migration 5/5 tests plus source checks pass; Windows visual acceptance is pending.


## Settings icon fitting correction

The supplied Fluent path data uses a 24×24 artboard. Settings icons now explicitly apply a uniform `size / 24` geometry transform before creating the PathIcon, rather than placing unscaled coordinates inside a smaller control and clipping them. Sidebar navigation uses a centered **20 DIP** frame; option rows, headings and column settings use **16 DIP**. Original optical padding, aspect ratio and relative stroke weight are retained, with native DPI scaling and no rasterization. The offline generator owns this correction so regenerating the icon catalogue cannot remove it.

Coverage/generation/source checks and WinUI-reference C# semantic compilation pass. All 148 SVG path geometries were checked against scaled 16/20-DIP bounds. These are geometry/source checks, not a native Windows screenshot; verify the rebuilt sidebar at 100/150/200% DPI.


## 1.6.9 — Acrylic tray menu

Right-click rapid’s notification-area icon for a native **WinUI 3 MenuFlyout**, with theme-aware **Desktop Acrylic**, 16-DIP Fluent vector command/submenu icons and 8-DIP overlay corners. A dedicated invisible owner allows the menu to open while the main window remains hidden. Existing commands, speed-limit checks and background-download choices are retained and refreshed on opening. Native flyout controls handle keyboard navigation and dismissal.

High contrast and unsupported Acrylic use a readable solid surface. If WinUI menu creation fails, the existing Win32 menu remains an accessibility/recovery path. No timer, web menu, tray-only process or background service is added. Exit still stops GUI-owned downloads; independent CLI owners keep running in their terminals.

App/setup version **1.6.9**, Windows identity **1.6.9.0**, extension manifests, website and local badges are synchronized. Portable tray/source/icon/website validation, customization tests (12/12), transfer-visual tests (5/5) and WinUI-reference C# semantic checks pass; Linux cannot run the Windows XAML compiler (exit 126). Native Windows Acrylic, keyboard/submenu dismissal, hidden-window operation, multi-monitor DPI, theme/high contrast and installation checks remain pending. Source only; no binary or ZIP delivered.


## 1.6.9 — Headless engine, shared jobs and ASCII terminal

Add `Rapid.Cli` to the solution and separate app/installer payload, with native HTTP(S) get/batch/resume, public static-site mirroring and file discovery/download modes. Interactive terminals render ASCII-only shaded 3D lettering, a twin-bump/tall-eye ghost mascot, bounded redraws, progress bars, byte totals, speed and ETA; plain/no-color/redirected/JSON modes remain accessible. The reference is [clisyntax.md](clisyntax.md).

CLI owners hold exclusive session/output leases and save separate atomic resume/live journals instead of overwriting the GUI list. The app coalesces background journal reads about every two seconds and projects read-only rows; local persistence, queue workers, destructive engine actions and GUI finish policies exclude them. A stopped owner is shown paused rather than stuck downloading. No GUI or service is launched by the CLI. Website/static parsing limits and private-data caveats are documented, not hidden behind a “full data” claim. Native Windows runtime and installer acceptance remain pending.


CLI validation for this change: **11/11 CLI/core tests**, local subprocess/ranged-resume fixture, site discovery **8/8**, setup-policy **5/5**, release regressions **20 passed / 2 platform/tool skips**, customization **12/12** and transfer visuals **5/5**. CLI and WPF setup compile; the Windows x64 CLI self-contained fixture publishes; the app-reference build and CLI publish resolve byte-identical core assemblies. WinUI-reference C# semantic compilation passes (reference-version warnings remain); full app XAML compilation is unavailable on Linux. Source/icon/installer/tray/website checks pass. The new website CLI feature passes eight-width static DOM/keyboard checks with WebGL disabled; the full SwiftShader/lens browser matrix timed out in this environment and is not claimed as passed for this change. No release binary/ZIP delivered; native Windows acceptance remains pending.


## 1.6.9 — Rounded hovers, softer selection and native color pickers

- Give sortable column buttons and read-only column-label hover surfaces explicit **6-DIP corners**. Keep sorting, reverse direction, spacing and keyboard focus behavior.
- Round all three confirmation-window action buttons explicitly to **6 DIP**, including Already downloaded → Download again / Open it / Cancel. Table-radius settings cannot flatten those buttons.
- Stop the whole highlighted row/selection from being lifted during drag-out: disable ListView item dragging and initiate ordinary row-element drags with a synchronous transparent 1px image. Only the native Move/Copy operation indicator follows the pointer. Multi-file export, Ctrl-copy/default Move, fixed modes, existing-file checks, CLI read-only protection and no source deletion remain.
- Reduce yellow selection's default opacity from **30% to 14%**. Settings → Appearance → **Highlight opacity** is now a **0–80% slider** with a visible percent value. Migration 9 softens the former default once, preserves nondefault custom choices, and retains later explicit choices. Restore appearance defaults resets it to 14%. High contrast uses full-strength Windows highlight, including on runtime high-contrast changes.
- Add the native WinUI **ColorPicker** to **all eight** hex-based Settings colors: accent, row text, selection, both progress endpoints and all three graph lines. Keep editable hex values, System for accent/text, accessible labels, no alpha, lazy picker construction and Settings Save/Cancel semantics.

Checks: transfer visuals/migration/color validation **7/7**, customization **12/12**, file drag policy **3/3**, source/icon/polish validators and WinUI-reference C# semantic compilation pass. Native Windows pointer/drag-preview/target behavior, ColorPicker keyboard/dismissal, light/dark/high contrast and DPI visuals remain acceptance tasks. Full Linux app build stops at Windows XamlCompiler exit 126. Source version stays 1.6.9; no binary or ZIP delivered.


## Fix for missing Core appearance APIs during build

A supplied Windows build log reported `SelectionHighlight` missing from `Rapid.Core` and `TransferVisuals.SettingsColor` missing, followed by XamlCompiler/MSB3073. The log also showed Core compilation skipped as up-to-date. Both APIs are present in `Rapid.Core/TransferVisuals.cs`; a mismatched/stale engine or incomplete source-folder update can produce these C# failures. The later XAML error is secondary, not evidence of malformed XAML.

**Replace the complete `Rapid` source folder, including `Rapid.Core` and `tools`, not only `Rapid.App`.** Then run on Windows:

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1 -Clean
```

The Core project now imports `tools/Core-Source.targets`, which fingerprints compile-input **contents**, not just timestamps. When source content or its file set changes, it invalidates only generated intermediate engine/reference assemblies before compilation and commits the stamp only after successful compilation. Unchanged builds remain incremental. This also catches timestamp-preserving source copies over existing bin/obj outputs. Design-time compiler stubs are not invalidated, and no downloads/settings/NuGet files are removed. Build diagnostics now explain this particular Core API mismatch rather than blaming the trailing XAML failure.

Regression checks: `python tools/test-core-source-freshness.py --dotnet dotnet` reproduces old-timestamp copying and verifies that a real dependent .NET consumer resolves both APIs; it also checks unchanged incremental builds, compiler-failure recovery and added/deleted files. `pwsh -File tools/test-build-diagnostics.ps1` covers the API-mismatch hint and scoped cleanup. Full Windows WinUI/installer rebuilding remains unverified in this Linux workspace. Version remains 1.6.9; source only.


## 1.6.9 menu and Settings navigation polish

The download context menu no longer reserves an empty checkmark column. Show/Hide hidden downloads remains available from row, empty-list and keyboard menus, with its action named explicitly. The file-category selector is now an icon-only dropdown (video, archive, audio, pictures and other types), with full menu labels and an accessible tooltip/name for the current category. Both filter controls have transparent normal/hover/pressed surfaces outside Windows high contrast. Settings navigation uses consistently sized native Windows Fluent glyphs instead of converted SVG paths.

Source version: **1.6.9**, Windows identity **1.6.9.0**. Windows runtime appearance, keyboard navigation, DPI and installer acceptance remain pending; no binary installer is included.


### 1.6.9 browser captures and downloading again

Right-click media capture now uses the clicked media's actual source rather than an enclosing page link. Exact signed URLs, frame referrers and matching observed custom request headers are retained. Automatic Chromium capture can pass custom authorization headers while keeping credentials only in bounded worker memory. The capture prompt no longer makes an unauthenticated HEAD request for the same browser-supplied address. Address edits are honored without leaking the browser session to another origin.

“Download again” creates an independent job: it must not borrow a different job's paused partial file or overwrite another job's owned output. Fresh HTTP filenames are atomically reserved, including for single-stream responses. HTML/XHTML error pages replacing binary content fail explicitly rather than being reported as successful downloads.

**Apply both halves:** rebuild/reinstall Rapid from the complete source, then reload the unpacked Chrome extension at `chrome://extensions` (or reinstall the newly bundled extension) and retry from the original page with a fresh link. Existing expired/saved bad URLs are not repaired automatically. Blob/data links, POST-only downloads, one-use endpoints that cannot survive replay, and browser-bound sessions may need to stay in Chrome. A link to an HTML watch/viewer page is not automatically a direct media file. Native Chrome/Windows end-to-end acceptance remains unverified here.


### Torrent drop popup (1.6.9)

Dropping one or more local `.torrent` files opens a Windows-styled confirmation popup for each file, before any transfer is added. It includes an expandable checkable folder/file tree with sizes, name/path filter, Select all/none, selected-byte totals, a native destination picker, available-space warnings, rarest-first/sequential/random piece ordering, and v1/v2 info hashes. The wide two-column layout stacks on narrow windows. Search does not discard hidden selections; Select all/none affects the full torrent. **Download** starts now, **Add for later** leaves it paused, and **Cancel** adds nothing. Shared boundary pieces may contain adjacent-file bytes; uploads stop when the selection completes. This does not add unsupported per-file priorities, seed mode, tags or separate incomplete-file storage.

Portable checks: `python3 tools/validate-torrent-popup.py`; `dotnet run --project Rapid.Tests -- --torrents` (6/6 passing). Native Windows TreeView/filter keyboard behavior, picker and DPI appearance still require runtime validation.


### Optional file connections in Setup (1.6.9)

Setup offers three separate, initially unchecked options: **.torrent files**, **.magnet link files**, and **magnet: links**. Rapid is registered for the current Windows account in Open with / Default apps, using the supplied file artwork as a dedicated Explorer icon. It does not replace another app's existing default or modify protected UserChoice settings. Choose Rapid in Windows **Settings → Apps → Default apps** or Explorer **Open with → Choose another app** if it is not already the default. Existing defaults can also determine which icon Explorer displays; its icon cache may take time to refresh.

Opening a .torrent shows the file/destination popup before adding anything. A .magnet file must contain one plain-text magnet URI and be no larger than 64 KiB; it and direct magnet: links show a confirmation (Download / Add for later / Cancel). These work whether Rapid is closed or already running. Magnet metadata is not available until peers are contacted after Download; it is not misrepresented as a preloaded file list. Only these supported types are registered, not generic HTTP/HTTPS or unrelated file extensions. Repair/update leaves previously registered choices intact when unchecked. Uninstall removes Rapid-owned registration without restoring or overriding third-party defaults.

The original image is retained in `Rapid.App/Assets/FileTypes/source.png`; `python3 tools/build-file-icon.py` reproduces the multi-size `.ico` without changing the app logo. Full Explorer/default-app/Windows installer acceptance remains pending.


### Setup XAML cache correction (1.6.9)

If Setup reports missing `Associations`, `TorrentAssociation`, `MagnetAssociation` or `MagnetProtocolAssociation`, replace the **complete Rapid.Setup and tools folders**, including both `MainWindow.xaml` and `MainWindow.xaml.cs`, then run `pwsh -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1 -Clean`. The Setup project now hashes XAML content before WPF markup compilation so older copied timestamps cannot silently retain obsolete generated fields. `python3 tools/test-setup-xaml-freshness.py --dotnet <dotnet-path>` tests real WPF generation, unchanged incrementality, old-timestamp source replacement and failure/recovery. Prune-package data fallback messages are not the cause of the missing-control build errors.


### Startup accessibility hotfix and installer activity (1.6.9)

A supplied Windows log traced a startup failure to COM `0x80070490` while subscribing to high-contrast events. This optional event service no longer gates construction: registration and cleanup are guarded, high contrast is read through Win32, and activation refreshes state if notifications are unavailable. Utility-window activation callbacks are also detached/guarded on close to avoid accessing a closed WinUI Window.

The installer uses readable neutral checkbox text/checkmarks/focus visuals, a dark compact scrollbar and direct action headings without promotional copy, green accent text or a version eyebrow. Activity/status lives above the fixed footer rather than below the scrollable settings. It remains visible during all operations, with static activity for reduced motion/high contrast and no invented percentage while the backend works. Completion is shown only after successful engine verification.

Apply the complete updated source and rebuild/reinstall with `pwsh -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1 -Clean`. This changes no download/history files and does not require resetting settings. Production-method fault-injection and portable build checks pass; actual Windows startup, installer display and system-theme switching still require verification.


### Torrent popup label/drop correction (1.6.9)

The folder/file tree now has an explicit node-content template so rows show actual names and sizes rather than `Microsoft.UI.Xaml.Controls.TreeViewNode`. Torrent info hashes use hexadecimal formatting rather than the MonoTorrent type name. The drop handler reads file paths, completes the Windows drop deferral, and only then queues the confirmation popup. It no longer holds Explorer's drag operation open while waiting for the user, preventing its icon/caption from lingering over other windows. Native Windows rendering and drag dismissal remain pending runtime verification; source/semantic and torrent engine checks pass.
