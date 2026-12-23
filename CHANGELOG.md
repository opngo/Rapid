# Rapid changelog

Consolidated implementation history, operating notes and validation status. Source changes are not a Windows-tested release.

## 1.6.9 — Torrent tree labels and lingering drop visual

- Bind the native TreeView item template explicitly to TreeViewNode.Content (the filename/folder label and size) and two-way expansion state. Without that template, the default presenter printed Microsoft.UI.Xaml.Controls.TreeViewNode instead of the file label.
- Complete the drop deferral immediately after reading local file paths, hide the drag caption/content/glyph, and enqueue confirmation after the drop handler returns. No metadata load, error dialog or user confirmation is awaited while the OS drop remains deferred; this releases the lingering Explorer icon/caption.
- Format v1/v2 torrent hashes with ToHex rather than InfoHash.ToString, which printed the type name.
- Validation: C# semantic compilation, popup/drop-order contracts, UI/redesign checks and all 6 native torrent engine tests pass. Actual Windows TreeView labels/expansion and Explorer drag-visual dismissal still need runtime verification.

## 1.6.9 — Fix launch-blocking accessibility subscription and restore visible setup activity

- The supplied rapid.log identifies a fatal COM 0x80070490 from AccessibilitySettings.HighContrastChanged during MainWindow construction. Make WinRT construction/subscription optional and exception-safe; a notification service failure must not prevent the window opening. Query high contrast through Win32 SPI_GETHIGHCONTRAST instead of unguarded WinRT reads throughout table/surface/tray drawing. Recheck on activation and keep live notifications when available.
- Make listener cleanup tolerant of COM failures and ignore queued changes after close. Unsubscribe utility-window activation on close and guard its content accessor against the closed-window COM errors also present in the log.
- Keep installer progress/status in a fixed row above the footer, outside the scrolling options. Always show activity during install/repair/uninstall; use static, non-percentage activity when reduced motion/high contrast disables animation. Stop animation on errors and show full completion only after the engine's verified success.
- Finish the interrupted installer appearance correction: explicit readable neutral checkbox/check/focus states, compact dark scrollbar with draggable thumb, plain Install/Update/Repair/Uninstall text, no version eyebrow or green accent text. Calculated normal-palette contrast is 16.5:1 primary / 9.8:1 secondary.
- Validation: Release Setup builds with zero warnings/errors; production watcher fault injection reproduces and survives 0x80070490, live changes, fallback activation, failed detach and late callbacks; installer appearance/progress, UI/redesign and C# semantic checks pass. Windows native startup, rendering and installation acceptance remain pending.

## 1.6.9 — Regenerate stale Setup XAML controls

- Supplied logs show two successful publishes followed by seven Rapid.Setup CS0103 errors for association controls absent from generated WPF fields. The SDK prune-package fallback is informational, not the failure. Stale markup caches or a mixed MainWindow.xaml/code-behind update are consistent with this output.
- Hash Setup Page/ApplicationDefinition content before MarkupCompilePass1. Invalidate only the current configuration's WPF markup caches when content changes, even if copied XAML timestamps are older; leave unchanged builds incremental. Commit the stamp only after a successful build and have IDE fast-up-to-date checks enter MSBuild.
- Add a targeted missing-Setup-controls diagnostic recommending complete Rapid.Setup/tools source replacement and a clean installer rebuild.
- Validation: actual WPF old-timestamp regression regenerates the four fields, unchanged build remains incremental, invalid XAML leaves the successful stamp untouched, and recovery succeeds. Release Setup build and publish pass. Native Windows installer/runtime acceptance remains pending.

## 1.6.9 — Optional Explorer torrent/magnet associations

- Add three independent unchecked Setup choices for .torrent, plain-text .magnet files and magnet: URLs. Modern Setup passes explicit choices to the NSIS backend; legacy Setup exposes the same options. Unselected options do not remove previously registered associations during repair/update.
- Register per-user Open with/Default apps capabilities and quoted open commands. Assign only previously unclaimed extension/protocol defaults; never rewrite UserChoice or replace another application's default. Uninstall cleans Rapid's registration and only removes a protocol/ProgID command still pointing to this installation.
- Use the supplied form-heat artwork for a dedicated 16/24/32/48/64/128/256px Explorer ICO. Preserve the original image and existing application/installer logo. Require the new icon in installer payload validation; notify Explorer after registry changes.
- Handle cold-start and already-running Explorer opens through a bounded current-user named pipe. Local .torrent opens the selection popup; a plain-text .magnet file (at most 64 KiB) or magnet: URL is parsed and confirmed before being added. Add for later does not start metadata retrieval.
- Validation: Setup builds with zero warnings/errors, NSIS installer fixture compiles, all 6 setup-policy tests pass, actual named-pipe relay checks pass, association/icon/source contracts and app C# semantic compilation pass. Windows Default apps, Explorer icon cache, file/protocol activation, registry cleanup and full installer acceptance remain runtime-unverified.

## 1.6.9 — Windows-styled torrent drop popup

- Expand the existing local .torrent preview into a two-column native utility popup before adding any transfer. Wide views show save/options/info beside the file tree; narrow views stack them.
- Add a native multi-select expandable folder/file tree with file sizes, name/path search, Select all/none, checked-file count/byte total and visible-file count. Filtering preserves hidden-file selections; all/none explicitly affect the complete torrent.
- Keep the native destination folder picker, rarest-first/sequential/random order, Download and Add for later. Show available drive space (or an honest unavailable message), low-space warning, total metadata size and v1/v2 info hashes.
- Cancel never adds a transfer. Selected paths/order are passed to the existing native torrent engine only after confirmation. No unsupported seed mode, per-file priority, tags or incomplete-directory controls are advertised.
- Validation: all 6 torrent tests pass, including loopback seeded verified-byte pause/resume and selected-file downloads; popup wiring, UI/redesign and C# semantic checks pass. Windows TreeView selection/filter interaction, folder picker, DPI and visual acceptance remain pending.

## 1.6.9 — Browser handoff and Download again reliability

- Right-clicking a linked image/video/audio now sends the media source, not its containing viewer/watch-page link. Browser-only blob/data sources get an explicit unsupported-source explanation rather than a substitute page URL. Keep exact signed query strings, frame referrers and matching observed request headers.
- Chromium automatic handoff now includes replayable custom headers observed for the exact download request. Keep this bounded, short-lived context in worker memory; do not persist credentials. Do not fabricate a Referer from a redirect's source URL. Preserve the existing browser fallback for non-GET/unknown requests, refusal and handoff failures.
- Do not issue a second unauthenticated HEAD from the capture dialog for a browser-supplied URL. Respect URL edits and proxy-protocol choices; discard stale representation metadata and clear browser session data on cross-origin edits.
- New download-list items cannot claim another item's partial file or overwrite its owned output. Atomically reserve fresh HTTP output names so simultaneous downloads, including single-stream ones, get independent files instead of racing on CreateNew. Existing items retain their own resumable path.
- Reject HTML/XHTML login/error responses that replace binary data between probe and body transfer, rather than marking a corrupt archive/installer/video complete.
- Portable validation: new browser/duplicate regressions, local-server byte verification, Chromium/context-menu/media/popup/overlay fixtures, release/reliability tests and app C# semantic compilation. Native Chrome+WinUI integration and real affected-site behavior still need Windows validation; no user example URL or failure log was provided.

## 1.6.9 — Aligned download menu and quieter category controls

- Remove the download menu's unused toggle/check column by making Show/Hide hidden downloads a regular, clearly labelled command. Empty-list and keyboard menus share the same state.
- Replace the file-category ComboBox with an icon-only transparent dropdown. Video, archives, audio, pictures, software and documents have category-specific glyphs; renamed rules also use their extensions. Keep full menu labels, an active-category tooltip and accessible name.
- Replace all 16 Settings navigation icons with consistently sized native Segoe Fluent outline glyphs, avoiding converted path artifacts. Keep native theme foregrounds and navigation selection feedback.
- Synchronize application, CLI, setup, extensions and current source documentation to 1.6.9 (Windows identity 1.6.9.0).
- Validation: 12 executed category-glyph cases, menu/accessibility/version contracts, Settings icon generation, UI/redesign, tray, website and CLI checks pass; C# semantic compilation passes. Source-only change. Native Windows rendering, DPI, keyboard and installer acceptance remain pending.

## 1.6.5 — Rebuild stale Core APIs after source copies

- Diagnose the supplied Windows build failure: Core compilation was skipped, while app compilation could not resolve `SelectionHighlight` / `TransferVisuals.SettingsColor`; XAML/MSB3073 followed as a secondary failure. Both APIs are retained in the current Core source.
- Add Core compile-input content fingerprints to catch timestamp-preserving source copies and added/deleted files. Invalidate only generated intermediate engine/reference assemblies when content changes; commit the stamp only on successful compilation and retain normal unchanged incremental builds. Disable the IDE-only fast up-to-date shortcut for Core so this check can run.
- Add targeted build-log guidance for mixed/stale Core API references and document complete-folder replacement plus one `-Clean` rebuild.
- Isolated real-MSBuild consumer regression verifies both APIs after old-timestamp copies, unchanged increments, compilation-failure recovery and file-set changes. Build-diagnostic fixtures and transfer-visual tests pass. Full native Windows XAML/installer validation remains pending; no binary delivered.

## 1.6.5 — Round table/dialog feedback and native Settings colors

- Apply explicit 6-DIP corners to sortable column buttons, non-sortable label hovers and the confirmation shell’s primary/secondary/cancel buttons, including Already downloaded. Keep generic control geometry independent of configurable table radius.
- Disable ListView selected-container drag/lift; use ordinary row-element dragging with an explicit transparent 1px bitmap set before presentation. Leave rows stationary and only expose the native Move/Copy badge. Preserve selected completed-file payloads, Ctrl-copy/default Move, target ownership and read-only CLI/missing-file guards.
- Lower selection default 30%→14%, replace its number entry with a labeled 0–80% slider, and add one-time settings migration 9 preserving nondefault custom strengths. Reset uses the shared default; high contrast overrides opacity and observes runtime changes.
- Pair every Settings hex field with native WinUI ColorPicker, editable hex, accessible swatch/labels, RGB-only output, Use color/Cancel draft behavior and System reset for accent/text. Retain prior valid values on malformed input.
- Portable visual/color/migration tests 7/7, customization 12/12, drag policy 3/3, source/icon/polish validation and WinUI-reference semantic compilation pass. Native Windows UI/drag/ColorPicker/DPI acceptance remains pending; Linux XAML compiler cannot run (126). Source only, no release binary.

## 1.6.5 — Headless CLI and bounded offline website mirror

- Add a real .NET console host using the existing `DownloadService`/segmented HTTP engine on a serial context. Implement raw HTTP(S) get/batch, pause-on-Ctrl+C, safe file-session resume, list/watch, plain/no-color/JSON modes and an ASCII shaded wordmark/logo-inspired ghost/progress panel. No GUI or web renderer is launched; no throughput improvement is asserted.
- Add per-session live/resume journals and exclusive session/output ownership. Project CLI jobs read-only into the app without duplicate workers, shared-list overwrites, GUI finish actions or destructive controls. Identify stopped owners using leases and normalize interrupted rows to paused.
- Implement bounded public same-origin static HTML/CSS mirroring with local-link rewriting and manifest, plus existing Site Explorer discovery followed by native-engine downloads. Enforce robots, scoped URLs, DNS-pinned public connections, no redirects/credentials, request/body/resource/time budgets and empty/link-free mirror outputs. Do not claim dynamic/private/server-data backup.
- Add `clisyntax.md`, updated README/privacy/current guides/website, separate CLI payload in run/install builds, headless PATH launcher and setup checks for active CLI owners. Retain the old PowerShell GUI adapter explicitly as legacy.
- Portable CLI/core and local end-to-end tests cover parsing/ASCII controls, snapshots/ownership/GUI isolation, site transport/budgets, offline rewriting, real engine mirroring, cancellation and byte-identical ranged resume. Native Windows terminal, GUI and setup acceptance remain pending; source only, no release binary.

## 1.6.5 — Acrylic tray menu and synchronized source release

- Replace the normal Win32 right-click popup with native WinUI 3 MenuFlyout controls, Desktop Acrylic, theme-aware 16-DIP Fluent vectors and 8-DIP flyout corners, including lazily created submenu presenters.
- Use a dedicated invisible, non-switcher owner so the menu works without restoring the hidden main window. Preserve tray actions, speed/background checks, native keyboard/dismissal behavior and disposal; retain the Win32 path for XAML failures. High contrast/unsupported materials use solid surfaces.
- Synchronize app/setup 1.6.5, Windows identities 1.6.5.0, extension manifests, fallback metadata/user agents, website, README, current markdown guides and local version badge. Keep prior changelog entries as history.
- Portable source/icon/website checks and WinUI-reference semantic compilation pass. Full Linux app build remains blocked by Windows XamlCompiler exit 126. Native Windows visual/interaction, DPI/theme/high-contrast, hidden-window tray and installer acceptance remain pending; no binary/ZIP produced.

## 1.6.2 — Fit Settings icons without clipping

- Normalize 24-unit Fluent geometry with a uniform size/24 transform before assigning it to native PathIcons. Width/Height alone did not scale the path data and could crop the artwork.
- Use centered 20-DIP navigation frames and 16-DIP option/header/column frames. Preserve artboard padding, proportions, theme colors and decorative accessibility behavior. Update the generator and regression checks together.
- All 148 vector geometries fit the scaled 16/20-DIP bounds; icon/source checks and WinUI-reference semantic compilation pass. Native Windows DPI/visual acceptance remains pending. Source 1.6.2 only; no binary built.

## 1.6.2 — Softer alternating rows

- Reduce default neutral row striping from 4% to 2% opacity, retaining translucent black-on-light/white-on-dark shading rather than opaque bands. Leave text, selection, hover and progress colors unchanged; high contrast still suppresses custom stripes.
- Migrate the old 4% default once (settings version 8); keep custom strengths and disabled striping. Restore appearance defaults and invalid-value fallback use the same shared 2% constant.
- Customization tests 12/12, transfer visual/migration tests 5/5 and portable source checks pass. Native Windows visual acceptance remains pending; no binary produced.

## 1.6.2 — Updated supplied icon and README header

- Replace the current logo source with the supplied 2048px transparent metallic artwork, preserving original bytes and authored alpha. Archive the prior 4096px source separately. Avoid re-keying already-transparent artwork so dark metal shading and soft edges survive.
- Regenerate the transparent master, 13 ICO sizes, website/extension assets and legacy installer artwork; app/setup consume the shared updated icon paths.
- Put the logo and lowercase rapid title at the top of README, with five local factual SVG badges for version, Windows x64, .NET 10, Apache-2.0 and source-only distribution. No fake CI status or external badge dependency. Version remains 1.6.2; no binary built.

## 1.6.2 — Stable Fluent corners and checksum-list experiment

- Stop assigning the configurable table radius to global control and overlay resources. Keep native controls/hover backplates at 4 DIP and menus/flyouts/dialogs at 8 DIP. Use separate row/progress radius resources, default table radius 4 and one-time migration from the old zero default. Rename the setting Table corner radius; preserve later explicit table-only square choices. Align setup buttons and queue day toggles to 4 DIP.
- Add experimental local UTF-8 GNU/BSD checksum-list import in Details → Integrity. Exact on-disk basename matching fills only the expected digest; hashing remains explicit. Bound byte/entry/line counts, reject duplicate/case-colliding and unsafe/path-based names, algorithm mismatches and unsupported signed/escaped input. Cancellation/unload prevents stale imported results; no listed filename is opened.
- Explain the experiment in Settings, update unique icon mapping for the renamed table setting, and move the website checksum-import feature to implemented (four experiments/five roadmap directions). Persistence/automatic verification remain planned.
- Manifest tests 6/6, visuals/migration 5/5, preferences 5/5, release regressions 20 passed / 2 skipped; source/icon and WinUI-reference semantic checks pass. Native Windows picker/theme/hover/DPI and full installer acceptance remain unverified.

## 1.6.2 — Modern native setup front end

- Replace the default stock wizard with `Rapid.Setup`, a custom WPF dark setup window: large typography, local branding, action selector, keyboard focus, high-contrast resources, work-area constraints and reduced-motion-aware activity. No fake percentage or timer-based installation simulation.
- Keep NSIS as a private silent engine. Publish a separate payload-free maintenance host first, bundle it in the payload, then embed the compiled engine in the final self-contained compressed setup host. Preserve optional signing at each executable layer and added WPF runtime license notices.
- Route Installed apps Uninstall/Modify to modern maintenance, relocate interactive maintenance out of the install directory before file changes, await backend results and verify expected files/removal. Block unsafe mid-operation close; keep data by default, require explicit app-data deletion/confirmation and reject unsupported/deletion-during-install flags. Retain quiet backend uninstall.
- Make silent backend failures nonzero/nonblocking; preserve running-app and fixed-directory guards. Extend -Clean to the setup project.
- Checks: WPF XAML/C# build and fixture single-file publication pass, NSIS modern-mode fixture compiles, setup policy tests 5/5, PowerShell and source/pipeline checks pass. No real application installer was built/installed; native Windows runtime/signing/DPI/repair/uninstall acceptance remains pending.

## 1.6.2 — Individual Settings vector icons

- Replace shared sidebar glyphs and keyword-based row glyphs with 148 explicitly mapped, distinct Microsoft Fluent vectors: 16 pages, 122 option/shortcut labels and 10 column settings. Include page headings, full-width rows and component rows without replacing their controls or routing.
- Use fresh native PathIcons with inherited theme colors, decoration-only accessibility and no font/network dependency. Preserve labels, tooltips and column checkbox names.
- Retain original SVG subset, deterministic offline generator, exact coverage/duplicate-artwork checks, Microsoft MIT attribution and installer license copying.
- Source/coverage and WinUI-reference semantic checks pass. Native Windows visual/DPI/theme/keyboard acceptance remains pending; no binary produced.

## 1.6.2 — XAML resource ordering and actionable build failures

- Move `ResourceDictionary.MergedDictionaries` before all ordinary resource entries in App.xaml, removing a property element interleaved with dictionary content. Add an all-XAML ordering regression check.
- Add `-Clean` to installer/run entry points for fixed project bin/obj directories only. Preserve downloads/settings/NuGet/artifacts.
- Capture timestamped publish/build console and binary logs; print/copy fresh XAML compiler output.json on failure instead of reporting only MSB3073. Ignore stale reports and stop packaging/launch on failure. Warn about private information in build logs.
- PowerShell syntax and diagnostic fresh/stale/success/cleanup fixture tests pass; portable source checks pass. Windows XAML/runtime and installer acceptance remain unverified here. Version stays 1.6.2; no binary produced.

## 1.6.2 — Selective remote ZIP and fuller mobile website

- Add explicit experimental public HTTPS ZIP directory inspection and selected range extraction in Plus → ZIP explorer, preserving local ZIP support. Require exact unencoded 206 ranges, stable strong ETag/If-Match and public DNS-pinned connections; reject redirects and full-download fallback.
- Reuse existing path, size, ratio, CRC and staged-publication defenses. Bound inspection/extraction network traffic to 16/256 MiB and 8192 requests; no whole-archive disk cache. Queue caps/proxy/resume integration is not included. ZIP64, split and encrypted archives remain unsupported.
- Enrich the feature website with three source experiments and six planned directions, real description filters, operating limits and engineering gates. Improve mobile spacing, wrapping chapter navigation, readable unbroken heading words, detail/filter tap targets and restrained background intensity. No mockups or fake telemetry.
- Checks: remote ZIP 6/6, local ZIP 7/7, crawler 8/8, release regressions 20 passed / 2 skipped; source and WinUI-reference semantic checks pass. Eight-width browser checks cover roadmap filtering, layout, keyboard/reduced-motion/lens/context recovery. Windows runtime/public-server matrix remains pending; Linux full XAML build blocked at exit 126. No binary produced.

## 1.6.2 — Editorial feature website

- Remove mock app layouts, generated charts, fake transfer activity and interactive product simulations. Present real source-implemented capabilities in varied typographic layouts, with expandable limitations and explicit experimental/planned boundaries.
- Add sticky chapter navigation, staggered feature compositions, a workspace ledger, scroll reveals and a decorative drifting text ribbon. Retain local typography, ASCII background and cursor-focus titles; support reduced motion, small screens and keyboard navigation.
- Refresh website validation for real content and six responsive widths. This is website/source work, not Windows runtime validation or a binary release.

## 1.6.2 — Native navigation and compact configurable drag-out

- Replace the Settings ListView/sidebar shell with native responsive NavigationView, pane toggle, accessible labels/tooltips and unified transparent pane/content backgrounds. Enable the same native toggle/responsive behavior in file Details.
- Replace the Experimental font glyph with a vector flask, avoiding missing-glyph boxes. Preserve Settings page routing and Save/Cancel behavior.
- Add persisted Copy, Move and default Move/Ctrl-copy drag modes under Appearance. Supply a 24px logo rather than the selected row/name screenshot, with a short Copy/Move data title and an async drag-image deferral. Destination applications retain control over their own drag captions and accepted operations; external moves still do not update rapid's saved paths.
- Update website and docs. Drag policy 3/3, preferences 5/5 and release regressions 20/20 pass; portable source/website and WinUI-reference C# semantic checks pass. Native Windows drag/navigation/theme/DPI acceptance remains outstanding; full WinUI build remains Linux-blocked at XAML compiler 126.

## 1.6.2 — Transparent logo correction

- Remove the supplied metallic image's RGB(20,20,20) matte and enclosed dark cutouts using a soft alpha transition, superseding the earlier background-preservation choice. Preserve original uploaded bytes separately.
- Retain full-resolution transparent artwork and regenerate app/website/extension ICO/PNG assets and installer art without the charcoal square. Validate transparent exterior/cutout and retained opaque metallic detail.

## 1.6.2 — Supplied metallic logo

- Replace previous folder/r branding with the supplied metallic logo, preserving the exact 4096px RGBA source and authored opaque charcoal background. Do not remove dark pixels.
- Regenerate 1024px master, 13 native ICO sizes, website and browser-extension PNGs; retain 20-DIP window icon sizing. Incorporate the logo into generated installer header/sidebar artwork; existing setup/uninstall icon references use the new ICO.
- Exact-source, master/frame and portable source/website checks pass. Windows shell cache, taskbar/DPI and actual installer presentation remain unverified; source only, version unchanged.

## 1.6.2 — Selection/progress customization and multi-series history

- Default main-table selection to configurable yellow, with adjustable opacity. Add independent active-row progress ramp from red at 0% to green at 100%, or a solid endpoint color. Completed-row fill remains hidden as requested previously; verified torrent piece positions remain real.
- Default table/progress and main-workspace control corners to zero, with an Appearance radius control. Shared corner resources follow the setting; explicitly styled secondary dialogs and OS window chrome may retain their own radii, so this is not a universal Windows-chrome override.
- Add independent graph download/progress, upload and logical-write colors, line thickness, latest-marker size and curved/straight rendering preferences. Invalid hex input keeps the prior valid value; preferences persist with settings.
- Rework History to use the observed window rather than unobserved blank minutes, sample plateaus once per visible second, force known completed progress to 100%, and draw a Task Manager-style grid with inset thumb-like markers, rounded non-overshooting visual curves, numeric shared rate scale, colored current-value legend and multi-series transfer overview. Logical writes use dashed strokes so overlap with downloads remains visible. Gaps remain gaps; CSV stays measured data.
- Physical disk read/write remains explicitly unavailable, not fabricated or inferred from transfer rates. Torrent upload only exists when reported; committed-byte logical writes remain unavailable for torrent/external video engines. No pre-opening speed history is created or persisted.
- Validation: visual preference/history tests 4/4, existing customization 11/11 and release regressions 20/20 pass. Portable source checks and WinUI-reference C# semantic compilation pass. Full WinUI build is Linux-blocked at XAML compiler 126; chart/native layout, high-contrast, DPI and interaction acceptance remain outstanding.

## 1.6.2 — Dark custom installer artwork

- Add custom dark sidebar/header artwork with lowercase rapid branding, pixel-stream folder composition and By Opngo typography. Retain editable PNG, deterministic BMP generation and an artwork-only preview.
- Add MUI2 dark surfaces/text/progress colors, standard child-control recoloring and best-effort native dark titlebar for setup/uninstall pages. Preserve per-user install, repair/update, process lock checks and explicit data-deletion confirmation. Windows message boxes remain OS-styled.
- Fix Firefox installer payload assembly to include the shared video overlay script, matching project-build packaging.
- Compile-check NSIS installer/uninstaller with a dummy payload using MakeNSIS 3.08; no warnings, test EXE discarded. Portable source and bitmap checks pass. No actual rapid payload/binary was built or installed; Windows visual/DPI/contrast/native maintenance acceptance remains outstanding.

## 1.6.2 — Website branding cleanup

- Use lowercase rapid in website display copy, hero/title and metadata; keep case-sensitive repository/build paths unchanged.
- Remove Scroll to discover and the visible ASCII/WebGL renderer badge. Retain fallback/context recovery without writing into a removed status node.
- Replace the header GitHub text/arrow with a local inline pixel-art cat icon, keeping accessible GitHub naming and the repository destination.
- Static and browser checks pass, including six widths, cursor lens, reduced motion and WebGL recovery.

## 1.6.2 — Cursor-focus website and varied feature layouts

- Bump app/project, Windows identity (1.6.2.0), browser extensions, website, current installer examples/notices and validation expectations. Preserve historical changelog and third-party upstream license contents.
- Remove the visible Pause motion button while retaining system reduced-motion behavior, hidden-tab suspension and static WebGL fallback.
- Add softly blurred per-letter title focus within a feathered cursor radius, with eased transitions. Coalesce pointer updates and only measure nearby/intersecting headings. Touch/coarse-pointer, reduced-motion and no-JavaScript paths keep titles sharp; semantic heading labels remain accessible.
- Vary feature composition with asymmetric columns, inset torrent art, reversed video content, staggered controls and split browser copy. Add restrained animated side signals and a source-to-saved-file bottom animation that pauses outside the viewport. All new animation is illustrative; no download/benchmark claim.
- Validation: portable source/website and version metadata checks pass; release regressions 20/20. Browser tests pass at six widths (360–1920), including controls, overflow, reduced motion and context recovery; cursor test confirms local zero-blur and reduced-motion reset. No native Windows build/runtime or installer verification was performed for this update.

## 1.6.1 — Table selection, actual sorting and refresh efficiency

- Fix saved sort choices not affecting the table: apply shared ordering after category/search/hidden filtering. Newest/oldest use recorded Added dates; sizes use actual reported bytes, with unknown values last in both directions. Stable ID tie-breaks prevent equal values from jumping between refreshes.
- Add reverse name/type and smallest-first choices plus clickable Name/Size/Date/Type headers with direction indicators and accessible labels. Normalize unsupported stored choices to Newest. Date means the displayed added date, not completion time.
- Give selected rows a distinct translucent accent highlight. Clear selection/context target on main-window pointer clicks outside the table; defer toolbar clearing until native release/click handling can consume the selected rows. Preserve native selection inside the table, right-drag marquee and file drag-out.
- Debounce search rebuilds by 140 ms and replace repeated per-row linear index searches with a shared reference-keyed visible-index map. Correct empty-state help to point to the list context menu for hidden downloads; do not add Show hidden to Plus.
- Validation: ordering 5/5, selection 4/4, feature settings 16/16 and release regressions 20/20 pass; portable UI/website checks and WinUI-reference semantic compilation pass. Linux full WinUI build still stops at Windows XAML compiler exit 126. Actual native pointer/toolbar/popups/high-contrast/DPI behavior requires Windows acceptance; no measured CPU/latency uplift is claimed.

## 1.6.1 — Local ZIP experiment and event-driven video overlays

- Add Plus → ZIP explorer (experimental): explicit local archive inspection, native multi-selection, destination picker, cancellation and selected extraction into a new folder. Preflight central-directory size/count/method/encryption before object parsing; bound archive/expanded bytes, ratio and paths; reject links, devices, traversal and case/file-directory collisions.
- Verify selected entry metadata again and check output size plus CRC before publishing extraction. Never overwrite existing output or auto-execute contents; remove staging on failure/cancellation. This is not remote partial-ZIP download; ZIP64, split, encrypted and non-stored/Deflate ZIP are unsupported.
- Replace video overlay's interval with coalesced DOM/resize/scroll/visibility/fullscreen events, cached candidates, ResizeObserver and bfcache lifecycle handling. Live enable/disable works without reload. No measured CPU/speed claims.
- Validation: ZIP 7/7, projects 10/10, inspector 9/9, release 20/20; adaptive policy 17/17 on this run (earlier timing sensitivity not conclusively fixed). Browser media/capture/popup/overlay authorization and lifecycle checks plus portable source/website and C# semantic checks pass. Actual Windows/native picker/extraction and real-browser visual/CPU acceptance remain outstanding; full WinUI build Linux-blocked by XAML compiler exit 126.

## 1.6.1 — Native file drag-out

- Enable native left-drag of completed rows as Windows storage items for Explorer copy/move, browser upload targets and compatible apps, including selected files and recorded folders. Disable list reordering; retain right-drag marquee selection.
- Export only known existing completed outputs, never guessed paths or active downloads; deduplicate and cap at 256 distinct items. Reject the whole invalid selection, and ignore self-drops in the torrent import handler. Resolve storage items asynchronously with a data-provider deferral.
- Offer copy/move operations to the target; never delete files from a drag-completion callback. External moves do not update Rapid's recorded paths. Destination upload/folder support is target-dependent.
- Validation: drag policy 2/2, selection 4/4, portable UI checks and WinUI-reference semantic check pass. Full Windows XAML build remains Linux-blocked; real Explorer/upload/move acceptance is outstanding.

## 1.6.1 — Persistent scheduled grabber projects

- Add Plus → Scheduled grabber projects with named scope/filter/page/depth settings, explicit-offset next-run/stop timestamps, once or elapsed-minute repeats, enable/save, run saved settings now, cancel, delete, refresh and selected-result review.
- Persist schedule claims before networking, serialize discovery and coalesce missed periods. Expired schedules disable permanently; once-only interrupted claims are not silently replayed. Closing the project manager leaves enabled schedules active while Rapid runs; application shutdown cancels discovery.
- Retain bounded pending/reviewed URL sets and use existing batch/download handling after review. No automatic downloads, local deletion or content-validator synchronization. Store writes are flushed/atomically replaced; malformed stores are preserved and disabled rather than overwritten. No claim of an atomic transaction across download submission and project acknowledgement.
- Validate project tests 10/10, Site Explorer 8/8, release regressions 20/20, overlay checks and portable source/website validation; C# semantic check passes. Full WinUI build is still Linux-blocked at XAML compiler 126; Windows/tray/sleep/multi-window acceptance is outstanding. Parallel mirrors, partial ZIP and application-wide interception remain separate unimplemented stages.

## 1.6.1 — Bounded Site Explorer and experimental browser overlay

- Add Plus-menu Site Explorer / HTML spider in a native utility window: explicit discovery, extension/page/depth controls, cancellation, multiselect results and ordinary batch review before download.
- Add same-origin/directory discovery with public-address DNS-pinned transport, no credentials/cookies/proxy/scripts, no redirects, conservative robots path rules/delays, response/time/result budgets and stop-on-access/rate-limit behavior. Not a complete offline browser or server filesystem explorer.
- Add default-off browser video overlay shared by Chromium and packaged Firefox builds. Top-level ordinary videos only; background validates opted-in/enabled preferences, excluded sites and matching observed same-tab media. Blob-backed streams use the existing popup; no DRM circumvention or page-supplied arbitrary tab IDs.
- Validate discovery 8/8, inspector 9/9, release 20/20; media/capture/popup and overlay authorization tests pass. Portable UI/website and WinUI-reference semantic checks pass. Windows build remains Linux-blocked at XAML compiler exit 126; native/browser visuals and public DNS/TLS acceptance remain outstanding. Scheduled projects, simultaneous mirrors, partial ZIP and broad OS interception are not implemented here.

## 1.6.1 — Experimental settings, About and HTTP range inspector (stage 1)

- Add beaker-icon Experimental section and move the existing persisted adaptive-connection control into it. Explain fixed versus adaptive ranges, connection pooling limits and unresolved policy-test timing failures; no speed multiplier claimed.
- Separate About as the final Settings section with By Opngo and a GitHub profile link. Rename Components & about to Components and retain upstream license attribution.
- Add native HTTP Segments inspector with observed byte-offset map, bounded range table and sampled active socket count. Snapshot values are immutable, captured under the range-list lock and session-only; retained observations are not presented as current connection activity after stopping.
- Explain existing extension Download All and m3u8/provider workflows in Browser Settings and website copy. No duplicate scheduler or invented new browser interception engine.
- Track the full requested scope in [staged browser/engine plan](docs/BROWSER-ENGINE-STAGES.md): bounded discovery, scheduled grabber projects, simultaneous mirrors, partial ZIP, overlay/add-ons and safe OS integration remain unchecked.
- Validation: inspector 9/9, feature settings 16/16, release regressions 20/20; media/capture/popup Node tests, portable UI/website checks and C# semantic compilation pass. Live Windows handoff, native WinUI runtime/build and visual acceptance remain outstanding. Existing two adaptive-policy timing failures remain unresolved.

## 1.6.1 — Expanded Details, transfer limits and integrity

- Separate History and Activity glyphs; retain measured History charts and add bounded session events plus pause/resume actions to Activity.
- Add Network with observed HTTP metadata, persisted per-file native HTTP/FTP limits composed with the aggregate limiter, and deliberately redacted diagnostic copying. Unsupported external engines are not given pretend limits.
- Add Integrity with explicit cancellable SHA-256/SHA-512/SHA-1/MD5 calculation and optional expected-checksum comparison; no automatic disk read, torrent-piece repair or malware/authenticity guarantee.
- Add [research cross-reference and prioritized roadmap](docs/ROADMAP.md), distinguishing current FDM features from its legacy 3.9 features and prioritizing reliability, torrent lifecycle, safe automation and authenticated remote access.
- Validation: inspector 8/8, release 20/20, reliability 9/9, feature settings 16/16; portable redesign/website and C# semantic checks pass. Adaptive connection-policy run: 15/17, with retirement-before-tail and plateau-reprobe timing expectations failing. Full WinUI build remains blocked by Linux XAML compiler execution (126); Windows runtime/DPI/lifecycle and real FTP acceptance remain outstanding. Source only, no binary or ZIP.

## 1.6.1 — Supplied folder/r icon and high-DPI sizing

- Replace app/website/extension branding with the supplied transparent folder/r artwork; preserve the exact upload as the icon source. Do not key out black pixels: black is intentional detail in this artwork.
- Build a 1024 px transparent master and 13 directly prepared Windows ICO rasters (16/20/24/28/32/40/48/64/72/96/128/192/256). Use Lanczos resizing, mild small-raster sharpening and a 2% optical inset to increase effective taskbar artwork size without clipping or changing Windows taskbar dimensions.
- Increase the native main/utility title-bar icon slot from 16 to 20 DIP, keeping existing full-color bitmap rendering and high-resolution source. Reduce adjacent margin to preserve title alignment.
- Validate all ICO sizes/transparency, retained opaque black detail and exact original-source preservation; portable XML/source and website checks pass. Windows shell caching/taskbar/DPI visuals require runtime verification; rebuild and recreate stale pinned shortcuts if necessary.

## 1.6.1 — Version update

- Update app/project, Windows identity (1.6.1.0), both browser-extension manifests, website, current documentation/installer examples and validation expectations to 1.6.1. Preserve historical changelog entries and upstream legal files.
- Source-only version update; no Windows binary or installer was built. Portable UI/XML and website checks pass.

## 1.6.0 — Capture-window summary and recorded shortcuts

- Explicitly restore native-style 4 px CornerRadius on capture-window buttons (including detached footer actions), text inputs and destination selection, rather than relying on inherited radius resources.
- Add a 56 px real Explorer association icon, two-line filename with full-name tooltip, category/extension, reported size with exact byte count, source/protocol/content type, configured connection maximum and overwrite behavior. Browser-captured/HEAD metadata updates the summary; unavailable size is labeled, never guessed. Reserve header/info space so delayed metadata does not push the footer out of the initially fitted window. Existing destination/free-space information remains.
- Replace manually editable shortcut fields with read-only binding displays, accessible Record buttons and explicit Disable controls. Capture real modifier/key state, canonicalize through the shared shortcut policy, reject unsupported/OS-reserved chords, preserve conflict validation and Save/Cancel semantics. Escape cancels recording; Tab/focus loss/unload stops it; default reset remains.
- Validation: preferences/recorder tests 5/5, release regressions 20/20; actual WinUI-reference C# semantic checks zero errors; portable XML/source checks cover rounded capture controls, file summary and key-event recording. Linux cannot run the full Windows XAML compiler (exit 126). Windows layout/DPI/focus/keyboard-accelerator behavior remains unverified.

## 1.6.0 — Version update

- Update app/project, Windows assembly identity (1.6.0.0), browser extension manifests and website to 1.6.0. Update current documentation, normalized installer examples and validation expectations. Preserve historical changelog entries and upstream legal files/certificate OIDs.
- Source-only version update; no Windows binary or installer was built. Portable UI/XML and website checks pass.

## 1.5.5 — Reference-style Settings, contextual conversions and YouTube MP3

- Replace square icon-only Settings navigation with a 210 px labeled/icon sidebar, compact selected rows, fixed page headings and scrollable native collapsible groups. Add dedicated YouTube/audio, arXiv, mirror and CLI/storage pages instead of one long Components page. Move transfer-performance controls into Downloads, with integer concurrency/connection sliders; retain reliability/proxy under Network. Settings content stretches with the separate resizable window rather than using a clipped fixed-size child.
- Add Fluent icons to the download-list context actions, queue entries and dynamically populated conversion actions.
- Remove Show hidden from the Plus dropdown. Keep a checked Show hidden action in the row menu and a minimal empty-list context menu so hiding every file cannot lock out recovery. Preserve Hide/Unhide, Undo and persistence.
- Add Plus → YouTube / page → MP3. An explicit native URL form creates one normal queued/site-video task; yt-dlp selects best available audio and ffmpeg converts it to MP3 with existing audio/cookie preferences. Both tools are required; no playlist is silently downloaded. Persist MP3 intent across restart and use yt-dlp's final postprocessed output path/size, not a guessed video path or size. Audio tasks sort into the Audio destination.
- Populate Convert to by source family: video offers MP4/H.264, MP4/MKV stream-copy remux, WebM/VP9 and audio extraction; audio offers MP3/M4A/FLAC/WAV/Opus; images offer PNG/JPEG/WebP/BMP/TIFF. Same-format encodes are omitted; remux remains available. Image conversions use the first frame; JPEG does not preserve transparency. Lossless output codecs cannot restore quality lost in the source. Unsupported/executable files have no pretend conversion menu.
- Add real ZIP/GZip compression for supported documents/text/subtitles and GZip decompression without ffmpeg. Work runs on streaming background IO and keeps the original intact. Converted paths are unique/reserved, cancelled outputs are cleaned up, ffmpeg subprocesses are killed/awaited on cancellation, and encoding uses a bounded two-thread setting.
- Validation: feature suite 16/16 including actual child-process MP3 argument/final-path framing, persistent audio intent, source-family menus, real ZIP/GZip roundtrips and cancellation preservation. Selection 4/4 and release regressions 20/20. WinUI-reference C# semantic check: zero errors. Portable UI/XML checks pass. Full Windows XAML compilation remains unavailable on Linux (exit 126); Settings rendering/accessibility and actual YouTube/ffmpeg codec interoperability remain unverified on Windows. No new binary.

## 1.5.5 — Screenshot feature audit and missing settings

- Preserve existing concurrency/connection limits, measured adaptive connections, shared HTTP/FTP speed limit, server Last-Modified timestamps, startup/minimize/close/background controls, clipboard confirmation, HLS/M3U8/DASH support and verified yt-dlp/ffmpeg installers. Do not add duplicate nonfunctional switches.
- Add persisted default video height/codec/audio conversion quality, explicit cookies.txt import/clear and metadata/chapter embedding. Wire settings to actual yt-dlp argument lists and metadata/playlist probes. Explicit format choices win; the modern format selector preselects a quality/codec-appropriate source. Cookie paths are passed as single process arguments; no automatic browser-cookie extraction. Embedding is opt-in and requires ffmpeg, with a clear missing-component error. Audio quality does not promise re-encoding of copied streams.
- Add a configurable 256–65536 KiB minimum redistributed piece size to the engine's actual range-splitting policy; preserve the existing 256 KiB safety floor and default.
- Add opt-in arXiv URL/ID parsing, canonical PDF downloads, paper-title lookup via the official Atom API and optional source/BibTeX companion tasks. Draft checkboxes override companion defaults. Unknown metadata falls back to the source filename; source/citation tasks have their own real transfer outcomes.
- Add opt-in user-configured HTTPS mirror lists for public GitHub release assets and Hugging Face resolve files, bounded manual origin-latency checks and ordered mirror/direct fallback. No unverified public proxy list is bundled. Requests containing cookies, custom headers, referrers, credentials or query strings bypass mirrors. Network failures after normal engine retries can try the next route; file ownership, entity/range validation and normal resume rules remain enforced. Disk failures/cancellation do not trigger route changes. Origin latency is not throughput or a trust guarantee.
- Add independent Windows completion sound, Popup/In-app/Disabled announcement styles and a taskbar-progress toggle. Existing completion-announcement preference still gates visual completion notices; sound is independent.
- Add configurable private runtime folder with browse/reset, bounded asynchronous installed-version probes and removal of Rapid-managed tool copies; verified install/update controls and PATH fallback remain. User-selected folders are not silently migrated. External runtime execution and removal remain explicit actions.
- Add a local CLI (list/add/pause/resume/hide/unhide/remove) with explicit per-user PATH installation, no remote management listener, bounded request sizes and watcher-driven file IPC rather than UI-tick polling. Remove only removes the task, never downloaded files. Rapid must be running; normal PowerShell execution policy applies.
- Add restart-based user/portable data migration. Copy to a staging directory before switching, retain the source and back up an existing destination, reject nested paths and do not follow links or replay queued commands. Download payloads do not move. Machine-protected credentials may not work on another PC; reinstall the CLI after changing storage mode. Maintenance/install/import actions are immediate/explicit, not reverted by Settings Cancel.
- Validation: new feature suite 11/11; customization 11/11; release regressions 20/20; reliability 9/9; transfer efficiency 5/5; preferences 4/4; connection-policy rerun 17/17. The full suite before the final additional bound test recorded 114 passed, 5 skipped and one timing-sensitive plateau-revisit failure; the isolated connection-policy rerun passed that test. C# semantic checks against WinUI references report zero errors. Portable UI/XML/website checks pass. Full WinUI XAML compilation still requires Windows (Linux compiler exit 126). Windows CLI/PATH/sound/storage/UI runtime and public arXiv/mirror/yt-dlp interoperability are not claimed verified.

## 1.5.5 — Completed speed label

- Show Completed instead of an em dash in the Speed column for finished downloads, including restored files. Use pale green in dark mode, readable darker green in light mode and system text color in high contrast. Bind color to Status so completion/retry/recycled rows update without rebuilding the list; running rates and other idle states retain their existing presentation.
- Validation: customization tests 11/11; C# semantic checks zero errors. Windows visual verification remains outstanding.

## 1.5.5 — Supplied teal R/globe icon

- Replace app branding with the user-supplied teal R/globe artwork, preserving the exact upload as Assets/rapid-icon-source.png. Remove only edge-connected near-black canvas from generated assets and fit the artwork on a transparent square.
- Generate 512 px app/website PNGs and Windows ICO sizes 16/20/24/32/40/48/64/96/128/256 for existing executable, caption, taskbar, tray and installer references. Refresh existing browser-extension icon assets, preserving grayscale off-state variants.
- Add tools/build-icon.py for reproducible generation (Pillow). Verified ICO size inventory and PNG transparency; Windows shell cache/runtime appearance remains unverified.

## 1.5.5 — Dark Acrylic, material-backed rows and active Mica tint

- Update app/extension/website version to 1.5.5 (Windows four-component identity and normalized installer paths: 1.5.5.0).
- Add Dark Acrylic to Appearance → Window material. It selects dark controls/captions plus a native Acrylic controller with .8 tint and .65 luminosity, in main and utility windows. Standard Acrylic retains its user-adjustable tint/luminosity. System high-contrast and unsupported-material fallbacks remain honored.
- Replace opaque two-tone row backgrounds with strictly alternating transparent/subtle neutral overlays. Both row types now reveal the window material; contrast remains configurable and never accumulates by row index. Acrylic modes use a lighter root guard so the native material is not hidden behind the earlier heavy guard. Inactive windows can still become solid by native OS policy.
- Set Mica's active TintColor, TintOpacity and LuminosityOpacity explicitly on every configuration change, in addition to the explicit theme and inactive FallbackColor. Previously only fallback was pinned, leaving the focused material unpinned. Retain the Mica root contrast guard and native activation behavior rather than forcing the window permanently active.
- Validation: customization/material tests 10/10 and preferences 4/4; portable UI/XML and website checks pass; C# semantic checks against WinUI references report zero errors. Full Windows XAML build cannot run on Linux (exit 126); active/inactive Mica and Dark Acrylic visuals still require Windows runtime verification. Source only, no new binary.

## 0.1.5.0 — Washed-out window contrast correction

- Stop mutating/passing XAML's framework-owned backdrop configuration to the custom Acrylic/Mica controllers. Each controller now owns its explicit-theme configuration and copies activation state from XAML, avoiding competing writers to the same Theme setting. Continue respecting native high-contrast and inactive material policy.
- Add a shared theme-matched root surface for the main and utility windows. Active material has a protective neutral tint; inactive/solid windows use an opaque theme background. Even an opposite-theme DWM surface can no longer turn dark-mode white labels into white-on-white content. Material remains partially visible while active; no continuously active Acrylic workaround is used.
- Remove the initial unthemed XAML Mica backdrop and start with a system theme page brush. Apply the contrast surface on appearance/activation changes; use the system background in high contrast.
- Validation: 10/10 customization tests, including worst-case opposite-theme compositing for both themes and active/inactive/solid states. C# semantic checks have zero errors; portable UI/XML checks pass. Windows activation/minimize/restore/transparency-off and screenshot verification are still required; source changes are not a runtime verification claim.

## 0.1.5.0 — Sidebar inspector and lower-cost UI updates

- Update app/Windows identity, both browser extension manifests, website and current build examples to 0.1.5.0. Source only; no new Windows binary is included.
- Replace the Details tab strip with native left-side NavigationView navigation. General, History and Activity remain available for all files; Pieces, Peers, Trackers and Files remain torrent-only. Increase the initial Details window to 860 × 700.
- Replace the category tile in General with the real cached Windows file-association icon, using the same safe synthetic-extension shell lookup as the download list. No thumbnail handler or executable is invoked to obtain an icon.
- Expand General with file name/type, category, exact byte counts, full path, added/completed times, engine/connection/proxy/request metadata and visibility. Add explicit Open file/Open folder/Copy address actions and an asynchronous one-time disk metadata read (existence, length, creation/modification times and attributes). Completed/missing files retain their recorded properties; unknown completion timestamps are labeled, not invented. Checksum verification remains opt-in.
- Expand Activity into a selectable property sheet with received/remaining bytes, state, progress, rate, ETA, engine, configured connection maximum, retry count, timestamps, output path and last error. Preserve native torrent session counters/order control without inventing packets or physical disk telemetry.
- History retains bounded, visible-page samples and shows a file/status/received/completion summary. Default completed files to Progress, show single-sample markers, explain unavailable pre-inspector history, and break graph lines across unsampled intervals. Measurement notes are expandable rather than occupying a large permanent paragraph.
- Only attach the selected inspector page to the visual tree. Unsubscribe/stop page timers on unload, skip hidden-host updates, suppress unchanged idle chart sampling, coalesce property-update dispatches and debounce graph resize storms for 120 ms. Skip hidden torrent pages and reuse piece-map cells; unchanged maps do not rebuild their visual tree.
- Main UI cadence is 500 ms foreground, 1 s inactive, 2 s hidden/minimized. Background schedules, persistence and clipboard checks retain a monotonic 10-second maintenance cadence independent of UI tick count. Transfer engines and bandwidth settings are unchanged; this is reduced presentation overhead, not a claimed network-speed improvement.
- Stop notifying IsComplete on byte/size-only updates; preserve progress visibility and terminal status notifications.
- Validation: customization/inspector 9/9, release regressions 20/20, reliability 9/9, preferences 4/4 and selection 4/4 (46 focused tests). Real-reference WinUI C# semantic check: zero errors. Portable UI/XML and website checks pass. Full Windows build remains blocked on Linux by XamlCompiler.exe exit 126; window-drag smoothness, CPU/memory savings, accessibility, launch actions and DPI visuals still require Windows runtime testing. No performance benchmark is claimed.

## 0.1.4.5 — Strict repeating neutral table stripes

- Use exactly two stable neutral background tones in a repeating even/odd pattern rather than translucent overlays over a vertically varying desktop backdrop. At default strength, dark rows alternate #202020/#292929; light rows alternate #F7F7F7/#EDEDED. No accent colors or cumulative row-index brightening.
- Refresh realized stripes after list ordering changes, and on load/recycling/theme changes. Keep zero-strength/high-contrast transparency behavior. Place native hover/selection tint above row content so those states remain visible over the opaque neutral pair.
- Six customization tests pass, including strict two-tone repetition over 100 rows in both themes. Windows rendering still requires visual verification.

## 0.1.4.5 — Full toolbar hover, fitted icons and true compressed rows

- Replace the main toolbar’s AppBarButton visual template with an icon-only, full-bounds 36 px layout. Avoid the stock template’s 56 px content minimum and asymmetric compact inner-border margins being clipped within a 36 px button. Preserve native AppBarButton commands, labels/accessibility and focus behavior; use native theme hover/pressed brushes and rounded corners. Scope the CommandBar’s compact/minimum metrics to 36 px.
- Fit shell icons uniformly inside an internal Viewbox, preserving the full native 32 px bitmap canvas. Remove nested external scaling and use density-specific icon slots: 20 px compressed, 24 px compact, 28 px comfortable/spacious. Clear inherited minimum size/padding and center the result.
- Centralize row height/padding/icon metrics. Apply density height to the ListViewItem container as well as its content, remove inherited minimum height, and bind the container maximum height so hover/selection cannot remain compact-sized around a compressed row. Zero group padding, hidden header heights and container margins. Reapply explicit metrics to realized and recycled containers when density changes.
- Validation: customization/layout tests 5/5, selection tests 4/4, preferences 4/4; C# semantic compilation against actual WinUI references has 0 errors. Portable UI/XML checks include toolbar template assignment, density-sized containers, zero group gaps and fitted icons. Full Windows XAML compilation and visual verification of hover/icon/DPI behavior remain outstanding.

## 0.1.4.5 — Search material and inactive-window theme correction

- Scope search-box text-control backgrounds so normal/focused/disabled states reveal the existing window material rather than covering it with WinUI’s opaque focused input fill. Keep a subtle neutral hover overlay, native accent focus stroke and 4 px corners. High contrast uses the system window surface instead of transparency. The search follows the selected window material; it does not independently force Acrylic over None/Mica.
- Explicitly pass the selected light/dark theme into native Acrylic and Mica controllers. Reapply configuration and matching inactive/system fallback colors when backdrop configuration changes. Acrylic also reapplies theme-appropriate tint and saved opacity/luminosity. Apply the same policy to utility windows and caption themes.
- Do not force input-active state or override Windows transparency/high-contrast policy. Inactive windows, battery saving, disabled Transparency effects and unsupported hardware may still use a solid fallback, but dark mode must not default to white.
- Validation: C# semantic compilation against real WinUI references and portable XML/UI source checks pass. Windows focus/unfocus rendering, multi-monitor/DPI and device transparency behavior remain unverified; Linux cannot execute WinUI XAML compilation or visual tests.

## 0.1.4.5 — Right-drag selection and reversible hiding

- Add mouse right-button marquee selection, a non-hit-testing overlay and native action menu on release. Preserve ordinary right-click and keyboard context routes; suppress duplicate pointer context events. Include an additive selection modifier and cancellation restoration. Auto-scroll at viewport edges; keep encountered row rectangles in scroll-content coordinates to retain virtualized selections. Defer grouping refresh during the gesture and batch toolbar updates.
- Add Hide from list / Unhide actions and a Plus-menu Show hidden downloads toggle. Hiding keeps transfers, progress and files unchanged; provide Undo and an empty-state recovery explanation. Persist hidden flags in download-list save/export/restore; old lists default visible. Show-hidden mode is temporary and resets on launch. Existing remove/file-deletion confirmation remains unchanged.
- Validation: new geometry/persistence tests 4/4, including all drag directions, scroll-coordinate overlap, counter/file preservation, restore/unhide and legacy defaults. C# semantic and portable UI source checks pass. Actual Windows pointer capture, virtualization/auto-scroll, modifier behavior and context-menu placement remain unverified.

## 0.1.4.5 — Version update

- Set the app, Windows manifest, both browser extensions and website version to 0.1.4.5. Update current installer examples and version checks; installer metadata derives from the project version. Preserve historical changelog entries.
- This is a version-only change; 0.1.4.5 is numerically lower than the previous 1.4.0 identity. No automatic upgrade or migration from that identity is claimed.

## Website — Animate torrent piece illustration

- Animate scattered torrent-piece cells with staggered, stepped brightness changes and varied durations. This is an illustrative website animation, not live swarm telemetry. Preserve filled cells, pause control and reduced-motion support; keep the ASCII background unchanged.

## Website — Restore torrent piece illustration

- Restore filled piece cells inside the torrent feature illustration. They represent torrent pieces, not decorative background blocks. Keep transparent panels and the ASCII-only ripple background; do not restore click-particle bursts.

## Website — Ripple-only background correction

- Remove solid accent panel/button fills, animated panel layers and colored click-particle bursts. Keep the ASCII ripple simulation behind transparent sections.
- Replace filled piece-art blocks with sparse characters, remove dense block-like atlas glyphs and use thin neutral preview progress strokes instead of wide accent fills. Keep scroll reveals and functional controls; continuous decorative motion is limited to the background ripples.

## 1.4.0 — Neutral rows, native search radii and ASCII website correction

- Shade native alternating row backgrounds with white/black overlays selected by actual light/dark theme, not the accent. Refresh on row load, data-context changes and theme changes. Respect high contrast; retain the appearance strength slider and accent-colored progress independently.
- Give Search and Close Search explicit 4 px corners. The website’s square-geometry requirement does not apply to native Windows controls.
- Render the interactive wave field entirely through an ASCII glyph atlas instead of reflective-water lighting. Cursor wakes and click impulses propagate through the simulation. Keep bounded work, hidden-tab suspension, pause/reduced-motion support, adaptive display resolution and context-loss fallback/recovery.
- Use self-hosted Departure Mono by Helena Zhang and Tobias Fried with its MIT license. Remove unused former website fonts. Use square corners, pixel-art icons, plain feature names and no eyebrow headings or numbered feature labels. Add stepped letter entrances, ASCII panel drift, icon steps, transfer-row reveals and bounded short-lived pixel click bursts. Preserve the supplied dL artwork.
- Link the website to https://github.com/opngo/Rapid; credit Opngo. Set the project RepositoryUrl to the new repository without changing required upstream legal attribution or enabling a remote updater.
- Validation: app C# semantic check 0 errors; portable native UI source checks include neutral stripes and search radii. Browser checks verify ASCII WebGL, actual Departure Mono font availability, square panel geometry, responsive widths and interaction/fallback controls. Desktop/mobile screenshots reviewed. Native XAML compilation and app visual/runtime checks still require Windows; real-device GPU/browser performance remains unverified.

## Website — Interactive water and current 1.4.0 features

- Replace the ASCII/parallax-like treatment with an actual WebGL height-field water simulation. Two RGBA8 targets pack current and previous heights at 16-bit precision; neighbors propagate waves, mouse movement injects wakes and pointer clicks add stronger impulses. Reflection lighting renders the result behind the entire page.
- Keep the black/green/orange identity, local fonts and supplied dL artwork. Introduce a title-only hero, restrained editorial typography, spacious sections, soft animated panel lighting and one-time scroll reveals. Avoid fake application screenshots or unsupported performance multipliers.
- Replace the outdated Downloads-heading/Add-download-button/status/progress-column mockup with an explicitly illustrative current table: compact toolbar, row-fill progress, Name/Size/Speed/Date, density and accent previews. Show real implemented features: adaptive HTTP transfers, recovery, native torrents, video format selection, customization, Details history, queues and scheduling. State dependency, telemetry and runtime limitations accurately.
- Add interactive website chart window controls, pointer tooltip and keyboard inspection, density/accent switching, bandwidth demo and build-command clipboard/manual fallback. No website demo starts transfers or changes app settings. No published binary is fabricated.
- Respect reduced motion, provide a pause control, suspend hidden-tab rendering, cap display updates at 30 fps and adapt resolution for slow devices. Recover WebGL context loss or show a static fallback. Static HTML/CSS/JS only; no runtime packages, Node server, third-party network requests or analytics.
- Validation: local asset/anchor and JS syntax checks; headless Chromium software-WebGL shader execution without page errors; cursor/click simulation exercised and ripple screenshot reviewed; density/accent/range controls, keyboard chart tooltip, reduced-motion initial state and context loss/restoration passed. No horizontal overflow at 360/390/768/1100/1440/1920 px. Desktop/mobile screenshots reviewed. Hardware GPU/mobile Safari performance still needs real-device testing.

## 1.4.0 — Table customization and history follow-up

- Replace the Progress table column with Added Date. Keep progress in the flush row fill and the Details chart, never as a configurable column.
- Add Compressed density (30 px) alongside Compact (40), Comfortable (48) and Spacious (60). Scale file icons down in compressed rows.
- Appearance now controls column visibility, order and widths: Name (required/stretching), Size, Speed, Date, Status, ETA, Type, Source, Uploaded and Upload speed. Include minimal/detailed presets and restore defaults. Rebuild recycled row bindings on data-context changes; save layout in per-user settings.
- Add table accent/progress and text hex colors, font size, icon visibility, alternating stripe strength and date format. Invalid colors use system fallback; Windows high contrast overrides custom table colors. These colors target the table, not native caption/control palettes. Clamp hand-edited settings safely.
- Add a plain native History tab for all download types. Record once per second from opening Details, retain up to 3,600 samples in memory, and stop on close. Time filters: 1/5/15 minutes or current inspector session. Pointer tooltip/readout shows timestamp/value; copy visible samples as CSV. Hidden charts continue recording without redraw work.
- Plot measured progress, reported download rate, torrent upload counter deltas and logical committed-file byte deltas. Unknown progress and uninstrumented values remain gaps. Logical file writes are not physical disk I/O and are unavailable for torrent/external video engines. Physical disk read/write metrics are explicitly unavailable, not process-wide I/O misattributed to a download. History is not persisted and does not predate opening Details.
- Compare official IDM queue documentation, Transmission overview and FDM feature list; record useful future features separately in the implementation checklist, not as completed code.
- Validation: focused customization/history tests 4/4; full engine suite passed on repeat (94 pass / 5 skips). Earlier runs had timing-sensitive adaptive-connection assertions fail (refusal/retirement/revisit); those tests remain timing-sensitive rather than being disabled. WinUI C# semantic validation has 0 errors; portable UI validator 11 groups pass. Full Windows XAML build, rendering, column recycling, high-contrast behavior and chart interactions still need Windows runtime validation.

## 1.4.0 — Transfer efficiency

- Set the app and browser extensions to 1.4.0; display the three-part version when revision is zero while retaining support for nonzero revisions. The native Windows manifest and installer numeric version are 1.4.0.0; installer artifact paths use that four-part number.
- Coalesce fragmented HTTP/TLS reads in the existing pooled 128 KiB buffer before writing to disk, for both ranged and single-stream HTTP downloads. A 16 ms coalescing budget avoids deliberately waiting to fill the buffer on slow sources. Every fragment retains the inactivity timeout; partial bytes received before a stall are committed before retry so recovery makes forward progress. Preserve range bounds, validators, cancellation and post-write resume accounting.
- Increase the initial HTTP/2 per-stream receive window to 4 MiB to reduce initial flow-control stalls on high-bandwidth/high-latency paths. HTTP/1.1 fallback remains unchanged. This window is flow-control credit, not a new eagerly allocated application buffer.
- Unlimited bandwidth limiting takes a volatile fast path rather than contending on a shared limiter lock for every chunk. Enabled limits keep the existing serialized reservation policy; cancellation remains honored.
- Do not raise connection limits blindly or bypass host cooldowns, retry policy, explicit user limits or integrity checks. These changes target HTTP transfer efficiency; torrent swarm availability and video-source limits are not bypassed.
- Synthetic fragmented-read fixture (4 MiB + 19 bytes, 4 KiB fragments): 33 disk-write submissions versus 1,025 unbatched, identical bytes, using the same 128 KiB buffer. This is an operation-count result, not an internet throughput benchmark or guaranteed speed multiplier.
- Validation: complete engine run 89 passed / 5 skipped (ffmpeg unavailable and Windows DPAPI), followed by all 5 efficiency tests after adding a partial-stall regression. Core builds cleanly. WinUI C# semantic check and portable UI checks pass; NSIS compiles with a dummy 1.4.0.0 payload. Actual Windows XAML/app/installer runtime and real high-latency throughput remain unverified.

## 0.1.3.5 — Compact table and video follow-up

- Bound transfer rows to 40/48/60 px by density. Removed progress-child height feedback that could inflate rows. Added very subtle alternating system-accent tints; completed progress stays hidden.
- Speed is now its own column, without status text. Removed inline row action buttons. Toolbar pause/resume targets selection, or all downloads when nothing is selected.
- Settings navigation uses 40 px square icon buttons. Narrow toolbar search becomes an icon; opening it hides other toolbar controls and animates the search field (respecting system animation preference).
- General add already accepts magnets; clarify its placeholder and add a Paste magnet link entry beside Plus. Recognized video-site page URLs entered through general add route to the video finder.
- Add a separate native video-options window after site-video selection in finder and browser grabber, filtering available quality, source container and codec. Audio-only and combined formats request the exact source; video-only formats merge best audio and require ffmpeg. These are source selections, not arbitrary transcoding.
- Carry actual page titles and chosen extensions to initial row names/file-type icons. Show source-reported exact sizes when available, keep unknown/approximate merged sizes unknown, and parse real yt-dlp speed. Persist exact-format selection across restart.
- Only torrent downloads expose Pieces/Peers/Trackers/Files tabs and piece order. The piece map uses the available inspector viewport instead of a fixed small canvas.
- Compact shared confirmations include an icon and heading. Removal explicitly explains that files stay by default and disk deletion is permanent. Add standard overlay/menu/dialog radius resources.
- Validation: Core build 0 warnings/errors; application C# semantic check 0 errors (actual WinUI references, temporary XAML field stubs); portable UI validator 10 groups; release regressions 20 passed / 2 platform/tool skips; preferences 4/4; reliability 9/9. Full WinUI XAML compilation and all visual/DPI/interaction checks still require Windows. No Windows runtime validation is claimed.

## 0.1.3.5 — Editable shortcuts, appearance and native Acrylic

- Set app and both extension manifests to 0.1.3.5; current installer paths use all four components. Update version display and release comparison to retain Revision instead of truncating 0.1.3.5 to 0.1.3. No remote update channel is enabled.
- Add Settings → Keyboard with 16 main-window command bindings. Bindings can be changed, disabled with an empty field, or restored to defaults. Reject invalid/duplicate bindings and basic OS-reserved combinations; disable Save until corrected. Persist bindings per user.
- Use one preview-key router rather than fixed XAML accelerators/list paste handlers. Preserve text editing, native button Space behavior and Windows-key combinations. No keyboard hints in main-window placeholders, tooltips, empty-state copy or Help; documentation of bindings lives in Settings.
- Add compact/comfortable/spacious row density, progress-fill opacity, remembered normal-window size and reset appearance controls. Recreate row content after saving appearance settings to resolve updated layout/tint resources immediately. Completed/high-contrast rows remain clear.
- Replace the opaque-default Acrylic setup in main/utility windows with a native DesktopAcrylicController-backed SystemBackdrop, explicit adjustable tint/luminosity and default WinUI backdrop configuration/lifecycle handling. Reapply settings when backdrop configuration changes. Root surfaces stay transparent for live materials; unsupported Acrylic falls back to an opaque root. Settings explains Windows Transparency effects, battery saver, remote sessions and policy limitations rather than promising forced transparency.
- Validation: Core builds with 0 warnings/errors; new preference tests 4/4, reliability tests 9/9, release regressions 19 passed / 2 skipped (ffmpeg unavailable, Windows DPAPI). Application C# compiles semantically against actual WinUI references with temporary XAML field stubs; portable UI checks pass. NSIS maintenance script compiles with a dummy 0.1.3.5 payload. Windows XAML/runtime shortcut behavior, density rendering and Acrylic appearance still require Windows validation.
- Restore dependencies only beneath excluded `.cache/nuget/packages`. Remove generated bin/obj outputs before source delivery.

## 0.1.3 follow-up — Single toolbar, torrent drop confirmation and visible progress

- Remove the elevated Downloads heading. Move the native plus split-button and Settings into the same toolbar as filters, search and pause/resume. Use the actual Windows Add glyph (E710), replacing the previous link glyph. Sorting/category stay left; search stretches into the available space between All files and Pause with 6px side spacing and a 180px minimum instead of a fixed 200px width.
- Drag .torrent files onto the app or choose Open torrent file from the plus dropdown. Both routes open a separate native Add torrent window before any transfer is added: metadata/file sizes, checked file selector, select all/none, native destination-folder picker, piece order, Download and Add for later. Multiple drops are confirmed sequentially; cancellation does not add a transfer.
- Persist selected torrent paths through DownloadOptions, DownloadItem and DownloadStore. Apply real MonoTorrent file priorities before starting. Compute row size/verified bytes for the selection and finish on selected-piece completion, not full-torrent completion. Shared boundary pieces may contain bytes belonging to unselected files; the popup explains this.
- Fix row-fill resource resolution: explicitly merge Themes/Generic.xaml into application resources, name and directly reference RapidRowProgressFillStyle rather than depending on implicit theme discovery in the loose-resource app. Set fill height from the laid-out row and increase tint to 24% for HTTP / 28% maximum for verified torrent segments. Completed/high-contrast rows remain unfilled.
- Core builds with zero warnings/errors. Torrent tests now 6/6, including selected-file completion with excluded pieces still missing and persisted selection. All application C# passes semantic checks against WinUI references with temporary XAML field stubs; portable XML/UI checks pass. Real Windows XAML loading, drag/drop and visual appearance still require Windows validation.
- Keep restored NuGet packages under excluded `.cache/nuget/packages`, not snapshot-visible `.nuget/packages`, to avoid repeating the workspace budget overflow. Build outputs are removed after checks; source only.

## 0.1.3 — Native torrents, inspector and Windows UI refactor

- Add MonoTorrent 3.0.2 in process; remove the unused qBittorrent adapter and settings. Magnets, local .torrent files via native picker, .torrent URLs and BitTorrent MIME types route through the native engine. Metadata downloads are bounded to 32 MiB; cache paths hash imported IDs rather than trusting them as filesystem paths.
- Persist torrent piece-order preference. Cache metadata/fast resume across cancellation and restarts. Implement rarest-first, sequential and random requesters; safely stop/restart a running session before changing its requester, as required by the library.
- Real verified bitfield snapshots drive scattered row fills and the inspector piece map. Large maps aggregate actual positions into fractional-coverage cells; no percentage-derived synthetic bitmap remains. Completed rows return to the default background.
- Native WinUI TabView inspector in a separate UtilityWindow: General, Activity, Pieces, Peers, Trackers, Files, with icons. Real size, verified pieces, connected seeders/leechers, rates, upload/payload/protocol byte counters, outstanding block requests and hash failures. The library does not expose packet counts; none are fabricated. Connected peers are not advertised as tracker-wide swarm totals.
- Add Settings → Torrents: DHT, per-torrent connection cap, per-torrent download/upload limits and default piece order. Uploading stops on completion. No automatic port forwarding. Manual proxy configurations are refused rather than silently bypassed; direct torrent sockets do not inherit the system HTTP proxy.
- Detach the visible main content from the hidden legacy navigation controller/template so the list reaches both window edges. Place sort and a single category dropdown on the left, search in the center and contextual action icons on the right. No category-display preference in Settings. Keep empty-state/header separation and count-driven visibility.
- Restore icon-bearing Settings sections on the left (superseding the previous top-tab change). Restore native WinUI text input chrome/selected accent underline and standard 4px/8px corners. Remove remaining zero-radius decorative cards. Context-menu Details targets the actual right-clicked row.
- Extension manifests are 0.1.3. Generate enabled/disabled icon sizes from the supplied dL artwork and flatten decorative extension surfaces, retaining keyboard-only focus indicators. Existing popup/naming regressions pass.
- Setup maintenance offers install/update, repair and uninstall. Cache the Setup as Maintenance.exe and register ModifyPath. Repair/update use the supplied payload, not an invented online updater. Uninstall retains app data by default; optional permanent app-data deletion requires explicit selection and confirmation. The prompt warns that files manually saved inside app data are included. Other download destinations are untouched.
- Project copy/assembly author metadata identifies Rapid; required Stretto and MonoTorrent attribution remains. Update app/manifests/current installer examples to 0.1.3.
- Validation: Core builds with 0 warnings/0 errors; torrent tests 5/5 (real loopback seeded transfer, partial cancellation/resume, byte hash, all piece orders, exact map bins and cache-path confinement); reliability 9/9; release regressions 19 pass/2 skipped. The historical permission-persistence test used ReadOnly to force failure, which does not block atomic rename on Unix. Replace that fixture with a blocked target directory while retaining all permission-state assertions; it now passes.
- All app C# semantically compiles against restored WinUI references with temporary XAML-name stubs. This checks C# API usage, not XAML generation/rendering. XAML parses as XML and structural UI checks pass. Full Windows build is blocked here because XamlCompiler.exe cannot execute on Linux. NSIS script compiles with a dummy payload; no Windows installer execution is claimed.
- Public-swarm/DHT/private-tracker acceptance, Windows XAML/runtime/accessibility/DPI and full-payload installer maintenance remain unverified. Track source completion separately from acceptance in `docs/PLAN-0.1.3.md`.

## Compact desktop UI and empty-state correction

- Default main window is 900 × 600 with narrower table columns, 56px rows and a 36px Downloads heading. Remove the summary line below the title. The top-right add action is an accessible icon-only plus split dropdown beside Settings.
- Correct stale empty-state visibility: derive it from the current filtered `_visible` count every refresh. Put the table header in a separate Auto layout row above the list and empty state, eliminating the header/icon collision. Keep only the empty-state title/icon, without accessory copy or an extra add button.
- Remove the details sidebar and toolbar details toggle. Row context-menu Details opens PropertiesDialog in a separate native UtilityWindow. Existing shared form popups also use native utility windows.
- Remove toolbar overflow and its About entry. Import/export and About are in Settings → Components & about. Settings uses horizontal section tabs instead of a sidebar. Project copy identifies Rapid, not Codex/Plexus; required Stretto/Apache attribution remains in the legal section and notices.
- Remove decorative card, input and row outlines; retain native keyboard focus where applicable. A full-width row template removes list-presenter inset; progress fills meet row edges and have 4px right corners.
- Add a decorative scattered percentage rendering path for magnet rows, merging to solid at completion. This is not piece availability. Current torrent support remains qBittorrent handoff: no native torrent progress or piece telemetry is claimed.
- Validation: all portable structural checks pass, all application C# files parse without syntax errors, and XAML parses as XML. Windows XAML compilation, runtime layout, scaling and interaction still require validation on Windows.

## Startup correction — Missing accent resource

- Fix the reported window-load failure: `AccentTextFillColorPrimary` is not an available Color key for this application. Replace that reference in `Rapid.App/Themes/DesignSystem.xaml` with theme-specific OS palette colors: `SystemAccentColorDark2` for Light, `SystemAccentColorLight3` for Default/dark, and `SystemColorHighlightColor` for HighContrast.
- Add a structural regression check for all three aliases and the removed invalid reference. All portable redesign checks pass. Actual Windows XAML loading still requires a Windows rebuild/run; no runtime-success claim is made here.
- Rebuild with `.\Run-Rapid.ps1` (without `-NoBuild`). Installed copies require a rebuilt Setup EXE and reinstall; recovery/resetting settings cannot fix a missing XAML resource.

## Website — Static ASCII WebGL redesign

- Replace the rejected panorama layout with a centered Rapid title, near-black canvas, vivid green and orange accents, self-hosted Space Grotesk / IBM Plex Mono, and inline SVG icons. No hero marketing hook.
- Implement a real two-pass browser WebGL renderer: procedural animated field into a framebuffer, then character-atlas postprocessing. Pointer interaction, pause/resume, three densities, green/orange switching, reduced-motion default pause and static fallback.
- Static HTML/CSS/JS only. Remove Node package/server and unused panorama assets. Open `website/index.html` or publish `website/` directly; Python HTTP serving is optional for local preview.
- Working illustrative file filters, row pause/resume, add-now/later dialog, light/dark preview, bandwidth slider, command copying, FAQs and scroll reveals. Entered URLs never generate network requests.
- Keep honest Windows source-build instructions and upstream/font attribution. No published binary or invented release URL.
- Chromium validation: real WebGL renderer active, no page errors; shader color/density/pause, filtering, queued additions and appearance toggle passed. No horizontal overflow at 360/390/768/1024/1440/1920px.
- Desktop Windows build and installer validation status is unchanged.

## Installer format change — Setup EXE

- `Build-Installer.ps1` now builds a conventional NSIS x64 Setup EXE instead of MSIX. The lower-level packaging script also defaults to EXE only.
- Add an early NSIS prerequisite check. The script does not download/install build tools automatically.
- Signing is optional: a default unsigned EXE does not require certificate creation/import. Windows reputation and organization policy remain in force. Optional existing-certificate signing is retained.
- `-Install` runs Setup; `-Install -Silent` uses NSIS `/S`. `Install-Rapid.ps1` now runs a Setup EXE rather than Add-AppxPackage.
- Per-user fixed install directory, Start-menu shortcut, protocol registration, Installed apps entry and uninstaller. Self-contained runtime payload; no service, admin request or automatic startup enablement. Uninstall preserves downloads and app data.
- Default output: `artifacts/<version>/Rapid-<version>-win-x64-setup.unsigned.exe` (without `.unsigned` if signed). No MSI is produced. Legacy MSIX backend remains optional, but is not invoked by the main build script.
- If switching from an installed MSIX, remove the old distribution first; data is not automatically migrated. Native Windows installer compilation/execution remains unverified here.

```powershell
winget install --id NSIS.NSIS -e
# Reopen PowerShell 7 after installing NSIS, then:
.\Build-Installer.ps1
.\Build-Installer.ps1 -Install
```

## Build correction — Windows compiler feedback

- Add the missing `Rapid.App.Services` import to `MainWindow.Tray.cs` so `StartupRegistration` resolves (CS0103).
- Remove the obsolete `_stateFilter` field and unreachable legacy action assignment (CS0414).
- The reported XAML compiler exit code 1 may be secondary to the C# errors; a Windows rebuild is required to determine whether a separate XAML issue remains. No Windows build-success claim is made for this correction.

## 0.1.2 — Window recovery, tray and background controls

- Manual launches show the main window, regardless of saved hidden-start preferences. A second launch signals the primary instance to restore its window; `--show` forces visible startup.
- Activate the main window before optional extension copying and StartupTask discovery. Select packaged storage before loading settings.
- Log startup stages and display fatal startup exceptions in a native error dialog instead of swallowing them and leaving an invisible process.
- Use a hidden top-level tray callback window to receive Explorer's `TaskbarCreated` broadcast. Re-register the icon after Explorer restarts; restore the main window if recovery fails. Catch callback exceptions and provide a fallback Windows icon.
- Add a background-download switch and start gate: OFF pauses active work on hide and blocks new queue/retry/scheduler starts. Reopening permits queued work; explicitly paused items stay paused until resumed. Hiding requires a live tray icon.
- Tray commands: show, add download, settings, open downloads, pause/resume all, speed presets/custom limit, background policy, log folder and exit.
- System settings expose tray visibility, close/minimize-to-tray, opt-in startup at sign-in, hidden automatic startup, resume on launch and keep-awake. Manual launches never intentionally start hidden.
- Add `Recover-Rapid.ps1`: optional explicit force-stop of Rapid in the current session, settings backup and hidden-start reset. Does not delete downloads, history, queues or credentials.

### Window recovery

```powershell
.\Recover-Rapid.ps1 -StopRunning
.\Run-Rapid.ps1
```

Force-stopping can lose recent uncheckpointed progress. Rebuild/reinstall MSIX to update an installed app; editing source or using `Run-Rapid.ps1 -NoBuild` does not replace old binaries. Diagnostics: `%LOCALAPPDATA%\Rapid\rapid.log` and rotated `rapid.old.log`. Redact signed URLs, cookies and private paths before sharing logs. The reported invisible-window failure has not been reproduced on the user's machine.

Background downloading requires Rapid to remain running. It is not a service and does not continue after Exit, sign-out, shutdown or sleep. The background gate does not control independently running qBittorrent transfers. Windows may put the tray icon in its hidden-icons overflow. EXE startup uses the current-user Run key; MSIX uses StartupTask and remains subject to Windows policy.

## Earlier source revisions — Transfer engine

- Prefer HTTP/2 with HTTP/1.1 fallback; preserve version policy through redirects. Allow additional HTTP/2 connections when stream capacity is exhausted, while retaining adaptive concurrency and host budgets.
- Force identity content encoding so byte-range offsets match bytes written to disk.
- Give metadata probes a 30-second header deadline, at most three attempts, jittered backoff and Retry-After handling. Do not retry caller cancellation or permanent 4xx errors. Host-budget waiting is outside the network deadline.
- Reject malformed probe Content-Range responses and incomplete single-stream byte counts. Bound non-range response-header waits as well as existing read-stall waits.
- Skip resume-sidecar writes when byte counts have not changed. Retain checkpoint cadence during active transfers and the existing failure checkpoint.
- Do not waste network retries on permission failures or Windows disk-full errors.
- Retain pooled buffers, asynchronous offset writes, preallocation, entity validation, sibling cancellation and host throttling. No arbitrary connection-limit increase, TLS bypass or full-file RAM buffering.

Speed controls include a global HTTP/FTP cap (KiB/s; 0 = unlimited), presets, concurrency limits, per-host limits, adaptive connections, timeouts and retries. Tray presets apply immediately; settings apply on Save. External ffmpeg, yt-dlp and qBittorrent engines have separate transport limits. No measured percentage speedup or guaranteed throughput gain is claimed. Resume metadata is not a power-loss durability guarantee.

## Earlier source revisions — Native UI and branding

- Rename solution, projects, namespaces, executable, launcher, assets, app-data folder and protocol/extension identities to **Rapid**. Retain original attribution and public upstream URLs. Existing Stretto data is not automatically migrated; renamed browser extensions require reload/re-pairing.
- One Downloads list with native `SelectorBar3` category filtering across all states, inset separators, table columns and horizontal row-fill progress. No visible Library/Transfers navigation, workspace tabs, category pills or green row status dots. Hidden legacy navigation fields and advanced queue commands remain for compatibility.
- Top-right settings; System/Light/Dark themes and opaque/Mica/Mica Alt/Acrylic modes. Material availability depends on Windows, accessibility and power settings.
- Shared `Themes/DesignSystem.xaml`: native type styles (28/20/14/12 DIP), semantic theme resources, 24-DIP outer gutters, 16-DIP row insets and 8/12-DIP related spacing. Standard 4-DIP control and 8-DIP overlay corners; contiguous rows remain square. Remove Compact density and forced system-accent overrides.
- Templated `RowProgressFill` control with a dependency property, `Generic.xaml`, TemplateBinding and explicit OneWay bindings. Suppress decorative tint in contrast themes while retaining native focus/selection. Some specialist legacy screens still have local typography/layout settings.
- Use the supplied dL artwork directly: preserve the 2048px RGBA source, export a 256px PNG and multi-resolution Windows ICO (16–256px). Browser extension icons remain separate.
- Show Windows Shell file-association icons, including before files exist, using synthetic names and `SHGFI_USEFILEATTRIBUTES`. No file execution, thumbnails or remote-path reads. Worker-thread extraction, bounded pixel cache, native handle cleanup and recycling-safe UI updates. Unknown types use generic file artwork; restart Rapid after changing associations.
- Ctrl+V opens the download popup with destination, filename, options, now/later actions, available HTTP HEAD metadata and local free-space hints. Normal text-field paste is preserved. HEAD rejection or unknown size does not prevent downloading.
- qBittorrent Web UI configuration, connection test and user-scoped DPAPI password protection. Magnet and HTTP(S) `.torrent` URL handoff with destination and start/stopped state. Remote Web UI requires HTTPS. Paths refer to the qBittorrent machine; free-space hints are local. Progress/seeding remain in qBittorrent; local torrent import and extensionless torrent detection are not included. Legacy browser/batch intake remains HTTP/media-oriented.

## Previous MSIX packaging work (superseded default)

Earlier revisions made the main launcher build MSIX with optional signing and explicit certificate trust. The current main build script instead creates Setup EXE, as described above. Do not pass the retired `-CreateDevelopmentCertificate`, `-DevelopmentSigning`, `-Publisher` or `-IdentityName` arguments to `Build-Installer.ps1`. The optional low-level MSIX backend is retained for compatibility, not selected by default.

`Run-Rapid.ps1` remains the build-and-launch script for development. Packaging uses PowerShell 7.2+, .NET 10 and the Windows/WinUI development prerequisites; NSIS is required for Setup EXE. No automatic prerequisite installation, trust import, elevation or persistent execution-policy change is performed.

## Validation and outstanding work

- Engine/test Release build succeeded with .NET 10 on Linux, zero warnings/errors. Current targeted reliability suite: **9 passed**, including the background-start gate.
- Earlier full engine run: **72 passed, 1 failed** (`requires fresh approval after revoking an extension`: failed permission persistence must be reported). This failure is outside the changed transfer code and remains unresolved; the full run predates the ninth targeted test.
- ffmpeg-dependent tests skipped because ffmpeg was unavailable; DPAPI tests skipped on Linux.
- Existing JavaScript capture/media/popup/naming regressions and XML/structural checks passed. C# and PowerShell syntax checks passed. Tray interop compiled separately against a logging stub; this does not validate Windows Shell behavior.
- Still required on Windows: complete WinUI build, startup/second-instance restoration, Explorer-restart recovery, startup registration, MSIX signing/install/upgrade, background transitions, qBittorrent integration and HTTP/2 benchmarking.
- Visual review: 100–200% DPI/text scaling, long names/status text, header alignment, keyboard focus, screen readers, all themes/materials, popup sizing, unknown metadata, cancellation and icon rendering. WinApp API discovery/analyzer/native UI automation were not run.

```powershell
dotnet run --project Rapid.Tests -c Release -- --reliability
dotnet run --project Rapid.Tests -c Release
python tools/validate-redesign.py
```

## Design references and provenance

Microsoft guidance: [geometry](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/geometry), [color](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/color), [spacing](https://learn.microsoft.com/en-us/windows/apps/design/basics/content-basics), [typography](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/typography), [resource dictionaries](https://learn.microsoft.com/en-us/windows/apps/develop/platform/xaml/xaml-resource-dictionary), [styles](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.style), [binding](https://learn.microsoft.com/en-us/windows/apps/develop/data-binding/), [templated controls](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/xaml-templated-controls-winui-3). Retained the project's WinUI 1.8 dependency rather than upgrading solely because a linked reference described SDK 2.0.

- [Upstream Stretto](https://github.com/Marek-Codex/Stretto-Download-Manager) base: `305e9ee7c319b681e678a0517bbedbdec8681528`.
- [win-dev-skills](https://github.com/microsoft/win-dev-skills) catalog: `a23a1df21bdd30967317cfcdab1f2874862ce3d0`.
- WinUI plugin: microsoft/winappCli v0.8.0, `696222f72e80c669671845bd6c7b0286eefab987`; consulted design/development skills. No third-party UI table library added.
