# Rapid roadmap and feature cross-reference

Source baseline: 1.6.2. This is a prioritized engineering plan, not a promise of release dates. Completed source work is not a claim of Windows runtime certification.

## Research and selection

Official references reviewed for this update:

- [Transmission](https://transmissionbt.com/about/): lightweight native UI, speed controls, watch directories, tracker editing, blocklists and web interface.
- [Free Download Manager](https://www.freedownloadmanager.org/features.htm): traffic control, scheduling, resume, BitTorrent, preview/conversion and remote control. Its Site Explorer, HTML spider, simultaneous mirrors and partial ZIP descriptions are explicitly **legacy 3.9 features**, not evidence that current 6.x implements them.
- [Internet Download Manager](https://www.internetdownloadmanager.com/features2.html): dynamic segmentation, connection reuse, recovery, scheduled queues, browser capture, categories, quotas and antivirus integration. Marketing speed multipliers are not performance targets or measured Rapid results.
- [aria2](https://aria2.github.io/): multiple sources, Metalink hashes, selective torrent files and RPC. A remote API requires its own authentication and threat model.

| Capability | Cross-reference | Rapid decision |
| --- | --- | --- |
| Segmentation, resume, browser capture, scheduling/categories | IDM, FDM | Existing foundations; improve reliability rather than duplicate controls. |
| Per-transfer traffic control | Transmission, FDM, IDM | Added persisted native HTTP/FTP caps composed with the existing aggregate budget. Torrent controls already live in torrent settings; external engines are not falsely advertised as supported. |
| Useful transfer diagnostics | Transmission and aria2's explicit engine state | Added observed HTTP facts and redacted export. Opening Details does not issue a probe. |
| Integrity verification | aria2/Metalink integrity concepts | Added explicit cancellable local-file calculation/comparison using existing checksum primitives. Not automatic repair, malware detection or proof of publisher identity. |
| History versus events | Monitoring and recovery workflows | Separate glyphs and purposes: measured History charts versus bounded Activity events and pause/resume. |
| Conversion and media capture | FDM, IDM | Already present; no duplicate conversion subsystem. Live provider/codec compatibility still needs testing. |
| Torrent recheck/seeding lifecycle | Transmission, aria2 | Next engine-level work; do not disguise whole-file hashing as piece verification. |
| Watch folders | Transmission | Planned with deduplication, safe destinations and explicit opt-in. |
| Remote access | Transmission, FDM, aria2 | Deferred pending authenticated local API and security review. No unauthenticated listener added. |
| Site crawl, partial archives | IDM; legacy FDM 3.9 | Later exploratory work, not bundled into this update. |

## Completed in this source update

- [x] ~~Give History and Activity distinct icons.~~
- [x] ~~Expand Details with Network and Integrity pages.~~
- [x] ~~Add persisted per-file native HTTP/FTP limits without bypassing the global budget.~~
- [x] ~~Show actual session HTTP observations and a bounded 128-event Activity log.~~
- [x] ~~Offer redacted diagnostic copying and explicit cancellable checksum comparison.~~
- [x] ~~Add focused tests and portable UI source checks.~~

## Priority 0 — validation and reliability gate

Before calling this a tested Windows release:

- Run real WinUI build and native window tests at 100/150/200% DPI, both themes, narrow sizes, keyboard-only operation and repeated Details open/close. Verify timer subscriptions and hashing cancellation on unload.
- Resolve adaptive connection regression timing: the current focused policy run passed 15/17; retirement-before-tail and plateau-reprobe expectations failed. Separate scheduler timing from behavioral regressions using deterministic clocks/barriers where possible; require repeatable passes and unchanged file hashes.
- Measure concurrent file caps against aggregate caps with a local throttled server: finite/unlimited combinations, cancellation, cap changes, starvation, reconnect and resume. Reservations already in flight may finish under their earlier timing; no byte-perfect instantaneous retiming is promised.
- Verify persisted-cap migration and actual FTP traffic on Windows. Keep unsupported external-engine controls disabled.

Exit: Windows build succeeds, native acceptance cases pass, policy regressions are reproducible and fixed, no leaked work after window closure. No throughput or CPU improvement claim without measurements.

## Priority 1 — torrent lifecycle and trusted integrity

**Torrent recheck and seed goals.** Depend on confirming MonoTorrent lifecycle APIs and safe serialized stop/recheck/restart behavior. Add explicit upload ratio/time goals, status and opt-in recheck with cancellation. Never delete user data on a mismatch. Acceptance: single/multifile torrents, missing/corrupt pieces, interrupted checks, restored goals and upload-limit enforcement on a controlled local swarm.

**Integrity workflow refinements.** Persist optional expected checksums separately from calculated results, add safe checksum-file import and optional verify-after-completion. Default remains explicit user consent before expensive disk reads. Acceptance: valid/malformed publisher files, huge files, file mutation during hashing, cancellation, locked files and no false match presentation.

## Priority 2 — automation without surprises

**Watch folders.** Depend on durable import deduplication and the existing destination-selection policy. Opt-in paths only; settle/debounce partial writes, reject unsafe names, never recursively watch download output by default. Acceptance: restart replay, duplicate files, network-share loss, partially copied torrents and inaccessible destinations without duplicate transfers.

**Queue budgets and scheduling refinements.** Build on existing scheduling, not a second scheduler. Add optional byte/time budgets with local-time/DST semantics and clear manual overrides. Acceptance: midnight/DST transitions, resume after sleep, competing queues and persisted budget resets.

**Connection-policy stability and visibility.** After Priority 0, expose measured reasons for connection changes without confusing configured ceilings with live sockets. Acceptance: slow server, plateaus, range rejection, changing validators and shared rate caps with byte-identical output.

## Priority 3 — security-sensitive integrations

**Authenticated remote control.** Start loopback-only, opt-in and read-only; depend on scoped tokens, origin/CSRF protections, rate limits, redacted logs and explicit revocation. LAN binding must be a separate consent step with TLS guidance. Acceptance: denied anonymous/stale-token access, hostile origins, path traversal, command injection, SSRF and unintended public binding. No arbitrary shell-command endpoint.

**Antivirus handoff.** Explicit scanner selection with structured argument handling, no interpolated shell strings and no claim that a clean exit guarantees safety. Acceptance: quoted/unicode filenames, scanner errors/timeouts, missing tools and blocked files.

## Later / evaluate before committing

- Metalink import and trusted multisource recovery: validate source identity and checksums before combining bytes; preserve current safe mirror fallback.
- Site grabber/download-all: opt-in scope, robots/site rules, URL budgets, recursion limits and credential isolation; never crawl automatically after pasting a page.
- Selective archive extraction: defend against traversal, decompression bombs and remote range inconsistencies before offering partial ZIP downloads.
- Accessibility/localization sweep and measured foreground/background efficiency. Preserve native UI and source-only distribution.

## Validation recorded for this update

Inspector upgrades 8/8, release regressions 20/20, reliability 9/9 and feature settings 16/16 passed. Portable redesign/website validation and WinUI-reference C# semantic compilation passed. Connection policy: 15 passed, 2 failed as described above. Linux cannot execute the Windows XAML compiler (exit 126); semantic checks do not validate XAML, layout or native lifecycle behavior. No binary/installer was produced.

## Requested browser/engine expansion

See [the detailed stages](BROWSER-ENGINE-STAGES.md) for Experimental/About/Segments work completed in source and unchecked crawler, grabber scheduler, parallel mirror, partial ZIP and integration projects. This extends rather than replaces the Priority 0 reliability gate above.

## Site discovery implementation update

Bounded static Site Explorer/HTML link discovery and an opt-in top-level video overlay now exist in source; see [operating limits and acceptance](BROWSER-ENGINE-STAGES.md). This supersedes the earlier future-only description of basic site discovery, not the requirements for persisted scheduled projects or complete offline copies. Parallel mirrors, partial ZIP and OS interception remain planned.

## Scheduled discovery update

Initial persistent once/periodic grabber projects are now source-implemented, with deadlines, crash-safe run claims, bounded results and manual download review. See [operating semantics](BROWSER-ENGINE-STAGES.md). Content-change synchronization, automatic downloading policies, parallel mirror sources and application-wide interception remain future work; selective ZIP entries now have a bounded experimental implementation.

## Working ZIP experiment and browser efficiency

Local selective ZIP extraction is source-implemented with defensive limits and CRC validation; it is not remote partial downloading. Overlay polling has been replaced with coalesced event-driven updates and lifecycle tests. Remote ZIP ranges are now source-implemented under strict experimental limits (see update below). Simultaneous mirrors and broad OS interception remain unimplemented. See the staged checklist and README for current tests and Windows limitations.


## Selective remote ZIP and public roadmap presentation

The HTTPS range-based ZIP milestone is now implemented in source: explicit inspect/select/download, strong ETag/If-Match, exact Content-Range checks, public-address-pinned connections, bounded metadata/selected-range reads and safe staged extraction. Local ZIP inspection/extraction remains supported. No redirects, sign-in, full-download fallback, queue integration or resumable remote session; see README and Stage 5 for budgets and incompatibilities. Remote tests 6/6 and local archive tests 7/7 pass. Windows UI/public-server acceptance is pending, not complete.

The mobile-friendly website now exposes three implemented source experiments (selective ZIP, bounded discovery and review-only scheduled discovery) separately from six planned directions: torrent lifecycle, watch folders, multisource/Metalink, queue budgets, checksum workflow refinements and authenticated remote control. Filter buttons only filter real descriptions; there are no simulated working feature switches. The existing reliability gate and unchecked engineering work remain unchanged.


## Checksum manifest import milestone (1.6.9)

Safe local GNU/BSD checksum-list import is now source-implemented as an experiment in Details → Integrity. It fills the expected digest for the exact on-disk basename; the user separately starts verification. UTF-8/size/entry/line budgets, duplicate/case-collision rejection, no path-based entries, cancellation and unload guards are implemented. Six focused tests pass. See CHECKSUM-MANIFESTS.md.

This completes only the manifest-import portion of Priority 1 integrity refinements. Persisted expected digests, verify-after-completion, signed-manifest verification and publisher authentication are **not** included. The website now distinguishes four source experiments from five remaining roadmap directions; future integrity refinements remain documented inside the import feature’s boundaries. Native Windows acceptance is pending.


## 1.6.9 tray update

Implemented in 1.6.9 source: WinUI 3 Acrylic tray menu with Fluent vectors and existing speed/background commands. Native Windows material, accessibility, multi-monitor DPI and hidden-window interaction acceptance remains open.


## Headless CLI and static-site mirror — 1.6.9

- [x] ~~Headless same-engine CLI, progress bars, shaded ASCII wordmark and logo-inspired ghost.~~
- [x] ~~Separate CLI owner/live journals, read-only app projection and native HTTP get/resume.~~
- [x] ~~Public bounded static HTML/CSS website mirroring and file discovery/download commands.~~
- [ ] Native Windows terminal/Ctrl+C, GUI projection, setup update/repair/uninstall and public-site compatibility acceptance.
- [ ] Dynamic browser-state backup, cross-origin site reconstruction, site-session resume, daemon/GUI ownership transfer and content-change synchronization are not implemented.

See [the CLI reference](../clisyntax.md). Website mirroring is unrelated to the still-planned simultaneous multi-source download mirrors.
