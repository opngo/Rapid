# Rapid 0.1.3 implementation checklist

Items are crossed out only after implementation and relevant local checks. Windows runtime checks are separate; a checked source change is not a tested release.

- [x] ~~In-process managed torrent engine (no Qt, no qBittorrent dependency).~~
- [x] ~~Magnet / torrent metadata ingestion, cancellation, resume and persistence integration.~~
- [x] ~~Verified-piece snapshot and accurate scattered row fill / piece map.~~
- [x] ~~Details: native separate window, icon tabs, size, protocol/data bytes and outstanding blocks (packet counts unavailable), seeders, leechers, peers and trackers.~~
- [x] ~~Sequential and randomized piece selection.~~
- [x] ~~Edge-to-edge main list; completed rows use default background.~~
- [x] ~~Center search, sort dropdown left, single file-category dropdown.~~
- [x] ~~Settings sidebar with icons, not top tabs.~~
- [x] ~~Standard WinUI geometry and focused input accent; remove decorative outlines without removing native focus.~~
- [x] ~~Extension: flat surfaces, matching supplied Rapid icon, version 0.1.3.~~
- [x] ~~Installer: installed-product maintenance, repair/update, uninstall and optional app-data deletion.~~
- [x] ~~Version 0.1.3 in app, extension and current output instructions.~~
- [x] ~~Dependency attribution and updated consolidated changelog.~~
- [x] ~~Core build and focused tests.~~
- [ ] Windows XAML build and runtime validation (requires Windows).
- [ ] Real multi-peer torrent validation, pause/restart, private tracker, DHT and installer runtime validation.

## Decisions and limits

- Use managed .NET torrent library in process; no separate daemon or GUI toolkit.
- Real piece completion only. No synthetic bitmap derived from percentage.
- Keep legal upstream attribution; describe the product as Rapid.
- No automatic remote binary updater without a configured, authenticated release channel. Update via a supplied Setup EXE.
- Do not remove downloaded user files during normal uninstall. Any settings deletion must be explicit.

## Checks completed in this workspace

- Core: .NET 10 build, **0 warnings, 0 errors**.
- Torrent tests: **5 passed**, including real loopback seeder → partially verified pause → persisted resume → matching SHA-256, plus actual requester changes and cancellation.
- Reliability: **9 passed**.
- Release regressions: **19 passed**, **2 skipped** (ffmpeg absent; Windows DPAPI requires Windows). Corrected the historical non-portable permission-failure fixture without removing assertions.
- App C#: semantic compilation with actual WinUI references and temporary generated-name stubs: **no errors**. Does not validate XAML compiler output, event hookups or rendering.
- UI: XML parsing and structural regression checks pass.
- Extension: popup and naming regressions pass.
- Installer: NSIS script compiles with a dummy payload. Not a complete app installer build or a Windows runtime test.

## Remaining acceptance / deliberate limits

- Actual Windows XAML compiler cannot run in this Linux workspace (Exec format error). Rebuild, launch and inspect on Windows before treating 0.1.3 as a release.
- No public torrent content was downloaded for testing. DHT, magnet metadata exchange with public peers, tracker authentication, multi-file layouts, IPv6 and wide-area interoperability still require testing. Current native listener is IPv4.
- Connected seeders/leechers are real connected peer counts, not tracker-wide population. Network packet counts are unavailable; real byte/block counters are shown instead.
- Uploading stops once a torrent finishes. No ongoing seeding service, full file-priority editor, tracker editor or remote torrent daemon is supplied.
- Native torrent sockets are direct, not system-HTTP-proxied. Manual proxy configuration fails closed. No automatic port forwarding.
- Installer maintenance updates from the Setup being run. There is no configured remote release channel. Optional app-data deletion is permanent and includes files manually saved inside that directory.

## Follow-up: toolbar, drop setup, progress

- [x] ~~Remove Downloads heading and place native plus/dropdown + Settings on the filter/search/pause row.~~
- [x] ~~Stretch search between All files and Pause, with small side spacing.~~
- [x] ~~Route native file picker and .torrent drops through a separate confirmation window.~~
- [x] ~~Add torrent file checkboxes, select all/none, destination picker, order and now/later actions.~~
- [x] ~~Apply and persist real file priorities; selected downloads finish independently of excluded files.~~
- [x] ~~Explicitly load/name/bind row-progress style and increase fill contrast; completed rows remain unfilled.~~
- [x] ~~Core build and 6 focused torrent tests, including selected-file completion.~~
- [ ] Validate toolbar sizing, fill visibility and torrent drag/drop on Windows.

NuGet restores for these checks use `.cache/nuget/packages` (excluded from workspace snapshots). No binaries are part of the source deliverable.

## 0.1.3.5 preferences and Acrylic

- [x] ~~App/extension four-part version and revision-aware display/comparison.~~
- [x] ~~Settings-only editable keyboard bindings, conflicts, disable/reset and no main UI hints.~~
- [x] ~~Central shortcut routing that respects text editors and native buttons.~~
- [x] ~~Density, progress strength, remembered window dimensions and appearance reset.~~
- [x] ~~Native Acrylic controller, tint/luminosity customization, lifecycle and opaque fallback.~~
- [x] ~~Preference tests 4/4, reliability 9/9, release regressions 19 passed/2 skipped.~~
- [x] ~~App C# semantic check, portable UI checks and dummy-payload NSIS compile.~~
- [ ] Verify editable shortcuts with keyboard layouts/focus changes on Windows.
- [ ] Verify actual Acrylic visuals with transparency enabled/disabled, battery saver and remote sessions.
- [ ] Verify density, restored sizing and existing/new utility-window appearance on Windows.

## Screenshot follow-up — 0.1.3.5

- [x] ~~Bound row heights, remove progress-measure feedback and add subtle alternating accent tint.~~
- [x] ~~Speed-only column; toolbar selection-aware pause/resume without inline row buttons.~~
- [x] ~~Square Settings navigation and compact animated toolbar search.~~
- [x] ~~General magnet entry and Plus dropdown shortcut.~~
- [x] ~~Torrent-only tabs and viewport-filling piece map.~~
- [x] ~~Video options window with real quality/container/codec filters, title/icon metadata, honest sizes and speed.~~
- [x] ~~Compact informative confirmations and standard overlay radii.~~
- [x] ~~Core build, semantic C# check, metadata regression and portable UI validation.~~
- [ ] Windows screenshots/interaction validation at narrow/wide widths, multiple DPI settings, high contrast, deletion and real yt-dlp downloads.

## 1.4.0 performance follow-up

- [x] ~~Update app/extensions to 1.4.0 and native Windows numeric identity to 1.4.0.0.~~
- [x] ~~Batch short HTTP reads in existing pooled buffers with bounded coalescing and per-fragment inactivity protection.~~
- [x] ~~Keep partial-stall forward progress, cancellation, range integrity and safe resume.~~
- [x] ~~Tune initial HTTP/2 receive window without inflating connection counts.~~
- [x] ~~Unlimited bandwidth-limiter fast path.~~
- [x] ~~Full engine suite, focused efficiency checks, semantic C# check, portable UI validation and dummy NSIS compilation.~~
- [ ] Real Windows throughput/CPU/disk benchmarks on high-latency HTTP/2 and HTTP/1.1 sources; full Windows UI and installer validation.

## Table and history follow-up — 1.4.0

- [x] ~~Replace Progress with Date; retain row fill.~~
- [x] ~~Compressed 30 px rows, typography, icons, stripe strength, table hex colors and date format.~~
- [x] ~~Persist column visibility/order/width, presets and restore defaults.~~
- [x] ~~Details History chart: time filters, hover values and CSV copying; bounded per-inspector history.~~
- [x] ~~Represent unavailable telemetry honestly; distinguish logical byte changes from physical disk I/O.~~
- [x] ~~Customization/history core tests, repeat full-suite pass, C# semantic and portable UI checks.~~
- [ ] Instrument real disk read/write throughput per transfer before enabling those chart metrics. Process-wide I/O counters also include non-disk traffic and must not be mislabeled as per-download disk activity.
- [ ] Windows validation of compressed rows, custom columns/recycling, high contrast, chart tooltips and time filters.

### Download-manager feature research (official documentation, checked 2026-12-10)

- [IDM queues](https://www.internetdownloadmanager.com/support/idm-scheduler/idm_queues.html): named queues, queue membership column, per-queue concurrency and scheduled start/stop. Rapid already has queue editing and scheduling. Candidate: queue-membership column with live notifications and a focused queue filter, without adding a permanent workspace sidebar.
- [Transmission overview](https://transmissionbt.com/about/): watch directories, blocklists, web interface, tracker editing and speed limits. Candidate: opt-in watch folder that opens the existing torrent destination/file-selection confirmation; never silently execute or start dropped files. Native WinUI stays; no Qt adoption.
- [FDM features](https://www.freedownloadmanager.org/features.htm): current traffic control, file management/scheduler, resume, BitTorrent, supported-site add-ons and media conversion. Rapid already has several of these. Candidate: alternate-bandwidth toggle with clearly scoped limits across HTTP/FTP/torrent/video engines. Do not claim one global cap unless every engine honors it.
- FDM lists multiple mirrors, partial ZIP and HTML Spider specifically under legacy 3.9, not as universal current capabilities. Mirrors would require proven byte identity, validator/size checks and independent credential scoping before integration.

### Prioritized future work (researched, NOT implemented in this update)

- [ ] Alternate bandwidth mode with per-engine enforcement and an explicit return-to-normal action.
- [ ] Queue membership column/filter and queue-aware live updates.
- [ ] Opt-in torrent watch folder with native confirmation and duplicate protection.
- [ ] Editable trackers with URL validation, private-torrent rules and no credential leaks.
- [ ] Verified mirror failover; never mix ranges from unverified sources.
- [ ] Remote control only after authenticated pairing, origin restrictions and a security review; never expose an unauthenticated listener.

## Website water follow-up

- [x] ~~Replace simple scene motion with real WebGL wave propagation and cursor/click impulses.~~
- [x] ~~Title-only hero, current feature sections and updated illustrative interface.~~
- [x] ~~Scroll reveals, whole-page water and soft animated panel lighting.~~
- [x] ~~Working appearance/chart/bandwidth website demos with explicit illustrative labels.~~
- [x] ~~Reduced motion, pause, visibility suspension, adaptive resolution and context fallback/recovery.~~
- [x] ~~Static asset/JS checks, Chromium WebGL/interaction checks, six responsive widths and reviewed screenshots.~~
- [ ] Real-device GPU power/performance, touch feel and Safari/Firefox visual validation.

## ASCII / neutral-row correction

- [x] ~~Neutral light/dark row shades, independent of accent progress; refresh on theme/data-context changes.~~
- [x] ~~Explicit native corner radius on both search buttons.~~
- [x] ~~ASCII glyph ripple renderer, not reflective water; static ASCII fallback.~~
- [x] ~~Departure Mono + MIT license, square website geometry, pixel icons, no eyebrows or feature numbers.~~
- [x] ~~More stepped text/panel/transfer/click animation with pause and reduced-motion support.~~
- [x] ~~Opngo credit and opngo/Rapid repository links, retaining upstream attribution.~~
- [x] ~~Source and browser validation plus reviewed desktop/mobile screenshots.~~
- [ ] Windows rebuild and visual validation of native stripe colors and search-button corners.

## Right-drag selection — 0.1.4.5

- [x] ~~Right-button selection rectangle and release-to-menu, preserving normal context routes.~~
- [x] ~~Gesture threshold, pointer capture/loss handling, cancellation restoration and additive selection.~~
- [x] ~~Edge auto-scroll with scroll-content coordinate caching for virtualized rows.~~
- [x] ~~Hide/Unhide, Undo and list-context Show hidden recovery without altering transfers or files.~~
- [x] ~~Persist hidden flags; keep older lists visible by default.~~
- [x] ~~Focused geometry/persistence tests and semantic/source validation.~~
- [ ] Windows runtime checks: all drag directions, empty-space starts, multi-selection, auto-scroll/reversal, display scaling, capture loss and release-menu placement.

## Search material / inactive backdrop — 0.1.4.5

- [x] ~~Search-scoped transparent normal/focused surfaces, neutral hover, native focus accent and high-contrast fallback.~~
- [x] ~~Explicit app theme and theme-matched fallback colors for Acrylic/Mica in main and utility windows.~~
- [x] ~~Reapply controller configuration on activation/configuration changes without forcing input-active state.~~
- [x] ~~Real-reference C# semantic and XML/source checks.~~
- [ ] Windows focus/unfocus tests in Dark/Light/System themes, Acrylic/Mica/None, high contrast, disabled transparency and multi-monitor/DPI configurations.

## Row/container fitting — 0.1.4.5

- [x] ~~Full 36 px toolbar-button hover/pressed surface without stock compact-template clipping.~~
- [x] ~~Uniform internal shell-icon fitting and density-specific icon slots.~~
- [x] ~~One row-metric source for content/container/icon dimensions; override inherited ListViewItem minimum height.~~
- [x] ~~Zero group/header gaps and refresh realized/recycled row metrics after density changes.~~
- [x] ~~5 layout/customization, 4 selection and 4 preference tests; C# semantic and portable XML/source checks.~~
- [ ] Windows visual tests for full hover bounds, complete file icons and actual 30/40/48/60 px row pitch at multiple DPI scales.

## 0.1.5.0 — Inspector and presentation efficiency

- [x] ~~Update app, manifest, extensions, website and current build examples to 0.1.5.0.~~
- [x] ~~Native Details sidebar; keep torrent-only pages scoped to torrents.~~
- [x] ~~Use actual Windows association icons, not category artwork in file details.~~
- [x] ~~Populate General and Activity with retained completed-file properties, accurate unknown values, real byte totals and timestamps.~~
- [x] ~~Add file/folder actions and asynchronous disk attributes without automatic hashing or thumbnails.~~
- [x] ~~History summary, completed-progress default, single sample marker and honest missing-history explanation.~~
- [x] ~~Unload hidden pages, stop/unsubscribe page work, debounce graph resizing, reuse piece visuals and slow inactive/minimized refresh.~~
- [x] ~~46 focused tests, zero C# semantic errors, portable XAML/source and website validation.~~
- [ ] Profile window-drag frame time, idle/background CPU and memory on Windows with realistic large lists and concurrent transfers; no benchmark claim yet.
- [ ] Windows build/runtime checks: sidebar navigation/keyboard accessibility, actual association icon appearance, completed/missing-file metadata, file launch consent, graph DPI/resize, tray/minimize/restore and schedules.

## 0.1.5.0 — Washed-out backdrop regression

- [x] ~~Own explicit-theme backdrop configurations; copy activation state without mutating XAML-owned theme settings.~~
- [x] ~~Protect main and utility root surfaces with theme-neutral active tint and opaque inactive fallback.~~
- [x] ~~Remove initial default Mica; use theme-safe startup and high-contrast system colors.~~
- [x] ~~Test worst-case opposite-theme compositing, both themes, active/inactive/solid modes; customization tests 10/10.~~
- [ ] Verify screenshots on Windows across activation, minimize/restore, light/dark, Acrylic/Mica and transparency disabled.

## 1.5.5 — Material-backed rows / active Mica

- [x] ~~Version 1.5.5, Windows identity/installer path 1.5.5.0.~~
- [x] ~~Dark Acrylic option with dark controls/captions in main and utility windows; persisted setting.~~
- [x] ~~Translucent repeating row overlays replace opaque stripes; reduce active Acrylic root guard.~~
- [x] ~~Explicit active Mica tint/luminosity and matching inactive fallback on configuration changes.~~
- [x] ~~10 material/customization tests, 4 preferences tests, C# semantic/source/XML and website checks.~~
- [ ] Windows focus/unfocus, transparency disabled, high contrast, Mica/MicaAlt and Dark Acrylic screenshot verification.

- [x] ~~Completed Speed column label with pale-green dark-theme text, light/high-contrast variants and status-bound updates (11 customization tests pass).~~

## 1.5.5 — Screenshot feature reference checklist

### Existing functionality audited and retained (not duplicated)
- [x] ~~Maximum concurrent transfers and configured connections per download.~~
- [x] ~~Measured adaptive connection growth/retirement (Auto Boost equivalent).~~
- [x] ~~Download speed limit and server Last-Modified timestamps.~~
- [x] ~~Startup on sign-in, start minimized and close/background behavior.~~
- [x] ~~Clipboard monitoring with link confirmation.~~
- [x] ~~M3U8/HLS/DASH stream support and optional ffmpeg.~~
- [x] ~~Verified yt-dlp/ffmpeg install/update and PATH fallback.~~

### Missing features implemented
- [x] ~~Minimum redistributed piece setting wired to range splitting.~~
- [x] ~~Video height/codec defaults; format picker preselection and explicit overrides.~~
- [x] ~~Audio conversion quality and opt-in metadata/chapters, with ffmpeg requirement.~~
- [x] ~~Explicit cookies.txt import/clear applied to yt-dlp transfer and metadata probes.~~
- [x] ~~Runtime folder browse/reset, installed-version inspection and private-copy removal.~~
- [x] ~~Opt-in public GitHub/Hugging Face HTTPS mirror lists, manual latency and ordered direct fallback.~~
- [x] ~~arXiv links/IDs to titled PDF, optional TeX/BibTeX tasks and per-draft companion checkboxes.~~
- [x] ~~Independent completion sound, notification style and taskbar-progress toggle.~~
- [x] ~~Installable local CLI with add/list/pause/resume/hide/unhide/remove; remove preserves files.~~
- [x] ~~Portable storage selection with staged restart migration, retained source/destination backup and no queued-command replay.~~
- [x] ~~11 new feature checks; focused customization/release/reliability/efficiency/preferences tests; isolated connection policy 17/17.~~
- [x] ~~C# semantic compilation and portable XML/source validation.~~

### Runtime verification / explicit limitations
- [ ] Windows end-to-end UI/PATH/CLI/sound/taskbar/storage migration and tool lifecycle validation.
- [ ] Real public arXiv metadata/source/BibTeX, user-configured mirror fallback and yt-dlp cookie/embedding interoperability checks.
- [ ] Investigate timing-sensitive plateau-revisit full-suite failure (114 passed, 5 skipped, 1 failure before final bound test; isolated rerun 17/17 passed).
- No unverified bundled mirrors, silent browser-account cookie extraction, claimed mirror throughput ranking, or invented remote latest-version value. Version controls report actual installed versions; verified update installs the publisher's latest artifact.

## 1.5.5 — Settings layout / context actions / MP3

- [x] ~~Labeled/icon Settings sidebar matching the reference, collapsible groups and compact rows.~~
- [x] ~~Downloads-first performance sliders; dedicated media/arXiv/mirror/storage pages; resize-safe content.~~
- [x] ~~Fluent icons for main download context actions and dynamic queue/conversion entries.~~
- [x] ~~Remove Show hidden from Plus; retain checked list/empty-space context recovery.~~
- [x] ~~Explicit YouTube/page MP3 task using best audio + real MP3 extraction, persisted and correctly routed/named.~~
- [x] ~~Source-family conversion catalog: video/remux, audio, first-frame images and native document compression.~~
- [x] ~~Unique output reservation, input preservation, bounded encoder threads and cancellation cleanup.~~
- [x] ~~16 feature tests, 4 selection tests, 20 release regressions, semantic compilation and XML/source checks.~~
- [ ] Windows visual/DPI/keyboard checks for Settings, context icons, empty-list hidden recovery and resizing.
- [ ] Live YouTube extraction and selected ffmpeg codecs/remux/image behavior on Windows; no unsupported transcoding/quality guarantees.

## 1.6.0 — Capture summary and key recorder

- [x] ~~Explicit native-style rounding on capture buttons/fields, preserved when footer buttons detach.~~
- [x] ~~Large actual file-association icon and metadata/transfer summary, with honest unknown values and bounded reserved height.~~
- [x] ~~Read-only shortcut displays with Record/Disable/reset, actual key/modifier capture, cancel/focus behavior and existing conflict validation.~~
- [x] ~~5 preference/recorder tests, 20 release regressions, C# semantic checks and portable XML/source validation.~~
- [ ] Windows capture-layout/DPI and keyboard recording/accelerator/focus verification.

## 1.6.1 — Folder/r icon

- [x] ~~Preserve exact supplied transparent artwork and its opaque black details.~~
- [x] ~~1024px master, 13 native ICO raster sizes, reduced optical padding and small-size sharpening.~~
- [x] ~~20 DIP full-color icon slots in main and utility title bars.~~
- [x] ~~ICO transparency/size/source checks and portable XML/website validation.~~
- [ ] Windows taskbar/pinned-shortcut/title-bar rendering across DPI scales.


## Details expansion (1.6.1 source)

- [x] ~~Separate History/Activity glyphs and add useful session events/actions.~~
- [x] ~~Add observed Network diagnostics, redacted export and composed per-file HTTP/FTP caps.~~
- [x] ~~Add explicit cancellable checksum comparison in Integrity.~~
- [x] ~~Cross-reference official competitor features and publish [future roadmap](ROADMAP.md).~~
- [ ] Complete Windows runtime acceptance and resolve two adaptive connection-policy timing failures; see roadmap validation gate.

## Browser/engine stage 1

- [x] ~~Add Experimental/lab settings, dedicated final About with Opngo link, and actual HTTP range inspector.~~
- [x] ~~Document existing browser Download All/m3u8, provider support and scheduler without duplicating engines.~~
- [ ] Complete the remaining [browser/engine stages](BROWSER-ENGINE-STAGES.md); do not expose placeholder experimental switches.

## Site discovery / overlay source slice

- [x] ~~Bounded cancellable static Site Explorer with native selection and batch review.~~
- [x] ~~Opt-in browser video button with observed-media/tab authorization and shared packaging.~~
- [ ] Windows/real-browser visual and public-network acceptance; remaining scheduled-grabber/mirror/ZIP stages stay in BROWSER-ENGINE-STAGES.md.

## Scheduled grabber projects

- [x] ~~Add persistent review-only once/periodic discovery schedules with explicit offsets, stop deadlines and shutdown cancellation.~~
- [x] ~~Add native manager, result review, durable claims, bounded URL memory and ten project regression tests.~~
- [ ] Complete Windows/tray/sleep/native multi-window acceptance and remaining mirror/ZIP/integration stages.

## Native drag-out

- [x] ~~Export completed recorded file/folder selections as native storage items, preserving right-drag selection and rejecting self-import.~~
- [ ] Windows Explorer copy/move, browser upload, folder handling, cancellation and modifiers acceptance; external-move path tracking remains unimplemented.

## Working experiments and efficiency

- [x] ~~Add bounded local ZIP inspection/selected extraction with CRC validation and seven regression tests.~~
- [x] ~~Remove overlay polling and test event coalescing, visibility suspension, bfcache and live settings.~~
- [ ] Windows ZIP/native picker and browser visuals/performance measurement; simultaneous mirrors remain future work. Remote partial ZIP now has a bounded source implementation below.

## Table correctness and efficiency

- [x] ~~Connect persisted sort choices to the table pipeline, add reverse header/menu ordering and stable unknown-size/tie handling.~~
- [x] ~~Add distinct row highlight and outside-click clearing with delayed toolbar clearing.~~
- [x] ~~Debounce search rebuilds and index stripe positions; add five ordering regressions.~~
- [ ] Windows native pointer-release/toolbar actions, popup interactions, selection/drag, high-contrast and header keyboard/DPI acceptance.

## 1.6.9 website and version

- [x] ~~Bump current metadata/identity/extensions and website to 1.6.9 / 1.6.2.0.~~
- [x] ~~Remove visible Pause motion control; add animated cursor-radius title focus with sharp touch/reduced-motion fallback.~~
- [x] ~~Vary feature layouts and add restrained side signals and off-screen-paused bottom download-flow animation.~~
- [x] ~~Validate six responsive widths, interactive controls, WebGL recovery, cursor lens, reduced motion and release regressions.~~
- [ ] Native Windows rebuild, runtime/DPI and installer acceptance remain required.

- [x] ~~Website: lowercase rapid branding, no discovery prompt/renderer badge, icon-only pixel-cat GitHub header link with accessible name.~~

## Installer presentation

- [x] ~~Add custom rapid sidebar/header artwork, deterministic BMP generation and dark MUI2/control/titlebar styling.~~
- [x] ~~Compile-check installer/uninstaller with a disposable fixture payload; retain maintenance/deletion safety logic.~~
- [ ] Windows 100/150/200% DPI, contrast, keyboard and actual install/repair/update/uninstall acceptance.

## Selection/progress and History refresh

- [x] ~~Add yellow selection/opacity, red-to-green ramp, independent colors and configurable square-default main-table/control corners.~~
- [x] ~~Add multi-series History, observed-time scaling, plateau sampling, rounded curves and outlined sample markers with configurable styles.~~
- [x] ~~Preserve unavailable metric semantics and raw CSV; validate preferences/history and semantic compilation.~~
- [ ] Implement and validate actual disk read/write instrumentation before plotting it; native visual/DPI/contrast and secondary-dialog radius consistency remain outstanding.

## Latest supplied logo

- [x] ~~Use exact uploaded metallic logo, preserve its charcoal background and regenerate app/website/extension/installer branding.~~
- [ ] Windows taskbar/DPI/shell cache and installer runtime acceptance.

## Native sidebar and drag refinement

- [x] ~~Replace missing Experimental glyph with a vector flask and use collapsible responsive NavigationView in Settings and Details.~~
- [x] ~~Unify pane/base material, replace filename drag preview with compact logo, add Copy/Move/Ctrl-copy modes and update website/docs.~~
- [ ] Windows keyboard/narrow sidebar/light-dark/DPI and Explorer/browser Ctrl-drag/caption acceptance.


## 1.6.9 — Selective remote ZIP and richer mobile feature site

- [x] ~~Public HTTPS selective ZIP inspection/extraction with exact ranges, strong validators, bounded network reads and reused safe ZIP extraction.~~
- [x] ~~Native ZIP form: explicit URL inspection, entry selection, destination and cancellation; preserve local workflow.~~
- [x] ~~Remote ZIP 6/6; local ZIP 7/7; crawler 8/8; release regressions 20 passed / 2 platform/tool skips; source and semantic checks.~~
- [x] ~~Fuller mobile-friendly editorial feature site with three implemented experiments, six planned roadmap directions, real filters, wrapping navigation and eight-width browser checks.~~
- [ ] Windows runtime/picker/HTTPS compatibility acceptance, public-server matrix and queue/resume/cap integration.


## 1.6.9 — Windows XAML build failure follow-up

- [x] ~~Fix App.xaml merged-dictionary property interleaved with resource entries and add structural regression coverage.~~
- [x] ~~Add safe explicit -Clean rebuilds and timestamped build/XAML failure diagnostics to run/installer scripts.~~
- [x] ~~PowerShell parser and process-fixture tests: fresh/stale/success handling and cleanup scope.~~
- [ ] Confirm the corrected source builds and packages on the reporting Windows machine; generic exit 1 is not enough to diagnose any remaining compiler crash.


## 1.6.9 — Distinct Settings icon coverage

- [x] ~~Distinct vector icons for all 16 Settings pages, 122 option/shortcut identities and 10 configurable columns.~~
- [x] ~~Preserve full-width/component row captions, text accessibility and native navigation/control behavior; no font fallback dependency.~~
- [x] ~~Original Fluent SVG subset, MIT notices, deterministic generator and explicit coverage/uniqueness tests.~~
- [ ] Native Windows visual/theme/high-contrast/DPI and keyboard acceptance after rebuild.


## 1.6.9 — Modern native setup

- [x] ~~Custom native WPF setup window with action selector, real activity, keyboard focus, high contrast and system-motion handling.~~
- [x] ~~Integrate standalone maintenance host/private NSIS engine/final single-file host build order, signing and .NET/WPF notice retention.~~
- [x] ~~Keep repair/update/uninstall, fixed per-user ownership, default data retention and explicit app-data deletion confirmation; block unsafe mid-operation cancellation.~~
- [x] ~~WPF XAML/C# cross-build, fixture single-file publish, NSIS modern compile, 5 setup policy tests and script/source checks.~~
- [ ] Real Windows complete payload packaging, 100/150/200% DPI, keyboard/high contrast/signing and install/update/repair/uninstall/data-retention acceptance.


## 1.6.9 — Fluent geometry and manifest import

- [x] ~~Separate table-only radius from global geometry; 4 DIP native controls, 8 DIP overlays; one-time legacy zero migration and setup-button alignment.~~
- [x] ~~Explicit cancellable bounded local GNU/BSD checksum-list import in Integrity, without auto-hashing or opening listed paths.~~
- [x] ~~Manifest 6/6, visuals/migration 5/5, preferences 5/5, release regressions 20 passed / 2 skips; source/icon/semantic checks.~~
- [ ] Native Windows hover/menu/picker/DPI/high-contrast and complete installer acceptance.


## 1.6.9 — Settings icon frame repair

- [x] ~~Explicitly scale 24-unit artwork into centered 20-DIP sidebar / 16-DIP option frames; preserve optical padding instead of clipping.~~
- [x] ~~Regeneration/coverage/source/semantic checks and bounds checks for all 148 vector artworks.~~
- [ ] Native Windows sidebar/row/header/column visuals at 100/150/200% DPI after rebuild.


## 1.6.9 tray update

- [x] ~~Implement WinUI 3 Acrylic tray menu with 16-DIP Fluent icons, hidden-window owner, checked submenus and native recovery path.~~
- [x] ~~Synchronize 1.6.9 / 1.6.9.0 metadata, website, README, current guides and local badge.~~
- [ ] Windows: verify tray-only opening, light/dark/high contrast/transparency disabled, Escape/outside-click/submenu keyboard dismissal, repeated open/close, Explorer restart and mixed-DPI taskbar placement.


## Headless CLI and static-site mirror — 1.6.9

- [x] ~~Implement `Rapid.Cli` with the existing `DownloadService`, ASCII shadow wordmark/ghost and terminal progress.~~
- [x] ~~Keep CLI journals isolated from GUI downloads; project live rows read-only without duplicate workers or GUI finish actions.~~
- [x] ~~Implement bounded public static-site mirror/local rewrites and discovered-file downloads with pinned scoped transport.~~
- [x] ~~Add clisyntax.md, packaging/launcher and documentation/website updates.~~
- [ ] Windows acceptance: narrow/large terminals, screen reader/plain mode, owner Ctrl+C vs watch detach, hidden/open app observation, crash/restart, active-CLI setup protection and install/update/repair/uninstall.


## 1.6.9 — Table/dialog/drag and color-picker polish

- [x] ~~Explicit rounded column-label hovers and Already downloaded action buttons, independent of table radius.~~
- [x] ~~Disable full-selection ListView lift and provide transparent preview/native-only Move/Copy indicator through row-element drag.~~
- [x] ~~Subtle 14% selection, 0–80% percentage slider, preserving one-time migration 9 and high-contrast override.~~
- [x] ~~Native WinUI picker for all eight Settings hex fields with editable hex/System/draft Save-Cancel semantics.~~
- [x] ~~Portable migration/color/drag tests and structural/semantic checks.~~
- [ ] Native Windows: all column hover/focus/pressed states; duplicate dialog actions; single/multi-file drag with Ctrl and fixed modes; stationary selection preview at 100/150/200% DPI; Explorer/upload target negotiation; picker keyboard/Escape/outside-click/Use color/Cancel/System; Settings Cancel; runtime high contrast.


## 1.6.9 — Core appearance API build mismatch

- [x] ~~Identify C# missing Core APIs ahead of the secondary XAML failure in the supplied log.~~
- [x] ~~Fingerprint Core source contents to invalidate stale generated engine/reference assemblies after timestamp-preserving copies.~~
- [x] ~~Verify actual dependent compilation against SelectionHighlight/SettingsColor after a simulated old-timestamp update, plus incremental/failure/file-set cases.~~
- [x] ~~Add build-diagnostic hint and complete-source/clean-rebuild instructions.~~
- [ ] User/native Windows confirmation with the complete source folder and `Build-Installer.ps1 -Clean`.
