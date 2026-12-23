# Browser and engine expansion — staged implementation

Source baseline: 1.6.2. Requested scope is tracked here across stages. Unchecked entries are not shipping functionality; Experimental must not enable an empty implementation.

## Stage 1 — truthful settings and range visibility (source complete)

- [x] ~~Experimental Settings section with a beaker/lab glyph.~~
- [x] ~~Move the actual adaptive HTTP connection-tuning control here, preserving Save/Cancel behavior and existing preferences.~~
- [x] ~~Separate About at the bottom of the sidebar; By Opngo and https://github.com/opngo.~~
- [x] ~~Add Details → Segments for native HTTP candidates with real range/committed-byte visualization, bounded text rows and sampled live connection counts.~~
- [x] ~~Explain browser Download All, supported-site providers and m3u8 handoff in Settings and on the website.~~
- [x] ~~Test real immutable segment snapshots, plus current media/capture/popup behavior.~~
- [ ] Windows native build, DPI, keyboard, page lifecycle and segment-map visual acceptance.

Segmentation already existed: unfinished byte ranges can split dynamically and HTTP transport pools connections when allowed. The new control exposes existing adaptive count tuning; disabling it uses the configured fixed connection count, not necessarily a single connection. Range snapshots are telemetry, not stable connection IDs. An incomplete range is not proof of an active socket, and no per-connection handshake/login measurements or 8× benchmark exist. Segment snapshots are session-only and not persisted. The map and rows retain the last sampled observation after stopping/completion, not a claim of current socket activity.

## Existing features retained, not reimplemented

- Browser context menu and popup Download All links/images: filters page links, sends a batch to desktop review, requires the paired desktop app. Does not silently crawl the website.
- m3u8/m3u/DASH detection from browser requests and MIME types: playlists appear in detected media; stream transfers use optional ffmpeg. DRM and guaranteed compatibility with every site are not supported.
- Supported-site video providers via optional yt-dlp. This is not yet a general arbitrary-code add-on framework.
- Named queues with enabled transfer windows and daily scheduling in queue management. Rapid must stay running; no background system service was added.
- Mirror fallback for configured public GitHub/Hugging Face downloads. This is **not simultaneous multi-source downloading**.

## Stage 2 — bounded Site Explorer / HTML grabber (source implemented)

- [x] ~~Core discovery service with explicit start/cancel and no automatic download.~~
- [x] ~~Same-origin and path scope, HTTP(S)-only links, extension filters, page/depth/byte/time budgets, deduplication and a request interval.~~
- [x] ~~Public-network destination policy revalidated across DNS and redirects; reject private/link-local/loopback targets for crawling. Never forward cookies or authorization across origins.~~
- [x] ~~Respect robots/site restrictions and stop on authentication, access denials and rate limits. Explicit user authorization remains required.~~
- [x] ~~Native preview/result selection and batch review (uses the configured download destination) before adding tasks. Site Explorer means browsing discoverable links/directory listings, not enumerating private server filesystem folders.~~
- [x] ~~Tests: cycles, hostile relative links/base URLs, redirects off-scope, oversized/invalid HTML, cancellation, duplicate URLs, extension filters and bounded memory/network use.~~

No JavaScript execution or full offline-site rewriting in the initial implementation. Offline browsing requires separate HTML/CSS/resource rewriting and safe local navigation. Downloading linked files alone must not be marketed as a complete offline copy.


## Stage 3 — persistent scheduled discovery projects (initial source implementation)

- [x] ~~Persist named discovery scope/filters, page/depth limits, once/periodic timing and an optional stop deadline.~~
- [x] ~~Integrate native project management and review into Plus, using ordinary download/batch handling after explicit review.~~
- [x] ~~Claim runs durably before networking, serialize discovery, coalesce missed runs, stop active discovery at its deadline and cancel on app shutdown.~~
- [x] ~~Persist bounded pending/reviewed URL sets without deleting any local downloaded files.~~
- [x] ~~Test restart/interrupted claims, overlapping ticks, failures, corrupt storage, stop deadlines, expiry, deduplication and failed writes.~~
- [ ] Content-validator-based synchronization of changed resources at the same URL. Current deduplication is URL-only, not content synchronization.
- [ ] Optional automatic-download authorization with project-specific destinations and quotas; current schedules only discover links for review.
- [ ] Native Windows lifecycle, sleep/tray, locale and multi-window acceptance.

Discovery has its own low-frequency timer; it does not replace or duplicate the existing queue scheduler that releases downloads. No system service is created.

## Stage 4 — simultaneous mirrors (Experimental)

- [ ] Separate explicit multi-source definitions from existing prefix-proxy fallback settings.
- [ ] Require matching entity size and trustworthy content identity before combining ranges; equal sizes alone are insufficient. Reject credential-bearing automatic mirror substitution.
- [ ] Single coordinator for shared range ownership, per-source limits, global/file bandwidth, cancellation and crash-safe resume metadata.
- [ ] Native source visibility showing actual bytes and failures without exposing credentials.
- [ ] Tests: differing same-size files, stale validators, corruption, redirect/auth isolation, source disappearance, retries, resume and final publisher hash.

No switch should enable this before byte-identity and recovery tests pass.

## Stage 5 — partial ZIP (Experimental)

- [x] ~~Bounded remote ZIP directory inspection over exact public HTTPS byte ranges with a strong stable ETag and If-Match.~~
- [x] ~~User-selected entries, stored/Deflate extraction, CRC/length validation, safe paths and atomic staged publication.~~
- [x] ~~Reject unsupported/encrypted/split/ZIP64 archives, redirects, encoded/full responses and entity changes. Never silently fall back to a full download.~~
- [x] ~~Tests for selective stored/Deflate retrieval, changed validators, CRC corruption, range/encoding rejection, network byte budget, cancellation and unsafe URLs, plus existing local malicious-archive tests.~~
- [ ] Broader remote fixture coverage: data descriptors, mid-body connection failures/timeouts, real public HTTPS servers, and Windows picker/UI/cancellation acceptance.
- [ ] Trusted publisher-checksum integration; CRC is not authenticity.
- [ ] Optional queue/bandwidth/resume integration; this explicit tool currently runs separately.

Public HTTPS/direct URLs only, no redirects, cookies, credentials, proxies or full fallback. Strong ETag required. Inspection: 16 MiB network cap; extraction: 256 MiB network cap; at most 8192 requests per operation. 64 KiB reads can include metadata/nearby unselected bytes; small archives may be effectively read in full. Existing 2 GiB archive / 1 GiB expanded / 10,000-entry / 200:1 / path budgets remain. No full archive is cached on disk. See README for exact operating limits.

## Later — browser overlay, add-ons and advanced capture

- [x] ~~Add opt-in experimental buttons on top-level ordinary HTML videos, with observed-media/tab validation and exclusion checks in the background worker.~~
- [ ] Browser visual/accessibility acceptance, iframe support and polished fullscreen/SPA/bfcache lifecycle. Current implementation hides buttons in fullscreen, updates top-level video buttons from coalesced layout/DOM events, caps at eight, and suspends/restarts on pagehide/pageshow. Blob-backed streams use the extension popup; no guessing among a tab’s playlists.
- [ ] Documented provider/add-on API: explicit install trust, versioned capabilities and restricted execution before third-party code support. Existing yt-dlp site support remains the supported provider path.
- [ ] Arbitrary-application interception is not a browser-extension capability. Evaluate an explicit OS integration/native helper with a threat model, uninstall rollback, user consent and clear HTTPS limitations. Do not install a TLS interception certificate or hook processes as a shortcut.

## Validation for Stage 1

Inspector tests 9/9 (including real segmented transfer observations), feature settings 16/16 and release regressions 20/20 pass. Browser media, Chromium capture and popup Node tests pass. Portable redesign/website validators and WinUI-reference C# semantic check pass. The live handoff test was not run successfully: it requires Windows LOCALAPPDATA, a running desktop app and a pairing state. Linux full app build still fails executing the Windows XAML compiler (126). Two previously recorded adaptive-policy timing failures remain unresolved; no speed improvement is claimed.

Official comparison sources and the broader reliability roadmap remain in [ROADMAP.md](ROADMAP.md). FDM's Site Explorer/HTML Spider/partial ZIP comparison refers to legacy 3.9 documentation, not a claim about current 6.x features.

## Stage 2 operating limits and validation

Open **Plus → Site Explorer / HTML spider**. Explicitly start a public HTTP(S) URL with default port, choose comma-separated extensions, page budget and depth. Discovery is limited to the same origin and directory containing the start page. Maximums: 50 pages, depth 3, 2,000 result URLs, 500 visited/queued pages, 4,000 extracted links per page, 1 MiB HTML, 256 KiB robots and 10 MiB total response-body budget, two minutes total. Basic robots wildcard/allow/disallow rules are interpreted conservatively; the longest applicable matching path wins, and reported crawl delays can slow requests further. Redirects are refused rather than followed; missing robots (404) permits discovery, other robots failures stop it. Authentication/access/rate-limit responses stop page traversal. The one-shot Site Explorer does not create a saved project; scheduled discovery is configured separately below. Neither workflow downloads files without review.

The production transport disables proxies, cookies, credentials and decompression, resolves destinations to public addresses and connects to a validated IP directly. Discovery therefore cannot use a corporate HTTP proxy or an authenticated site. Local/private and several special/documentation/transition IP ranges are rejected. Tests use an injected fixture transport and cover policy/parser behavior; real public-network/DNS/TLS and native Windows acceptance are still outstanding. This is bounded static HTML extraction, not a complete standards-compliant DOM browser. No JavaScript-rendered pages, full offline rewriting or arbitrary server-folder enumeration.

Stage 2 tests: **8/8**; inspector regressions **9/9**; release regressions **20/20**. Media/capture/popup tests and new overlay authorization/tab-isolation checks pass. Portable source/website checks and WinUI-reference C# semantic compilation pass. Full Linux app build still cannot execute XamlCompiler.exe (126). Earlier adaptive connection-policy timing failures are unrelated outstanding work, not fixed by this stage.

**Still not implemented:** content-change synchronization/automatic downloading of grabber projects, simultaneous mirror sources, arbitrary third-party executable add-ons, and application-wide interception. Existing queue scheduling, fallback mirrors, yt-dlp providers and browser handoff remain unchanged. Those features must not be inferred from this discovery implementation.

## Scheduled-project operating semantics and validation

Use **Plus → Scheduled grabber projects**. Create a project, set public start URL/extensions/page/depth limits, provide a next-run timestamp such as `2026-12-11T08:00:00-05:00`, choose repeat `0` (once) or `15–525600` elapsed minutes, optionally set a stop-after timestamp, then enable and Save. Dates require explicit offsets. Repeats are elapsed-time schedules, not daily wall-clock/DST recurrences. At most 20 projects are allowed. Discovery ticks every 15 seconds while Rapid runs, including tray operation; it does not run after Exit, shutdown or sleep. After sleep/restart, overdue periods coalesce into one due run, not one per missed interval. Stop deadlines permanently disable expired schedules.

One project discovers at a time. A durable claim disables a once-only project before network work starts; if the process dies mid-run, the once-only run is not silently replayed. An interrupted recurring run keeps its already-advanced next-run time. Status explains the interruption. Stop discovery cancels the active request; each run also inherits the crawler's two-minute budget. Saving/deleting project configuration is blocked during active discovery to avoid changing a live run's scope. Run now uses saved settings, not unsaved edits. Closing the manager window does not disable projects; disabling/saving or deleting affects future runs, and Stop discovery cancels the active run.

Results are durable and review-only. Refresh status/results, select links, then Review selected links to open the ordinary batch dialog. Downloads use the configured destination and normal queue/concurrency policy. Successful submission acknowledges matching pending URLs. There is no transaction spanning download-list persistence and project acknowledgement: a crash between these operations may leave results for review again. No exactly-once download guarantee is claimed.

Each project retains up to 2000 pending URLs and 4000 reviewed URLs, also capped at 65,536 characters per list; older reviewed memory can be evicted, and budgeted-out results may not be retained. URL deduplication does not detect a changed file at the same URL. URLs, including query strings, are stored in `grabber-projects.json` under the active Rapid data directory; avoid scheduling private token-bearing addresses. There is no imported login/cookie store. Atomic replace and flush precede activation; failed saves do not activate an unsaved project. Malformed/oversized stores disable project edits/scheduling without silently overwriting the original file. The project manager shows that warning. A persistence failure during a scheduled run stops the host timer and is logged; restart after resolving storage issues.

Validation: **10/10 project tests**, **8/8 Site Explorer tests**, **20/20 release regressions**, overlay authorization tests and portable source/website validators pass. WinUI-reference C# semantic compilation passes. The full app build remains blocked on Linux executing the Windows XAML compiler (126); actual Windows/tray/sleep/native visual acceptance is still required. Previously recorded adaptive-policy timing failures are not fixed by this feature.

## Local ZIP milestone and efficiency update

- [x] ~~Add a working local ZIP inspector and selected-entry extractor with cancellation, bounded preflight, safe-path policy and CRC/size verification.~~
- [x] ~~Add seven core ZIP regressions, including corrupt payload cleanup, unsafe paths, links, collisions, metadata changes and directory/encryption refusal.~~
- [x] ~~Remove the browser overlay polling interval; coalesce layout events, cache video candidates, suspend hidden-page work and handle bfcache/live settings.~~
- [ ] Native ZIP picker/extraction acceptance on Windows; real-browser layout/positioning/accessibility and CPU measurements.
- [x] ~~Remote range-based inspection and selected downloading are now source-implemented under the Stage 5 limits above.~~
- [ ] Stage 5 Windows/public-server acceptance remains outstanding.
- [ ] Simultaneous authenticated/identity-validated mirror sources remain unimplemented. Existing mirror routing is still fallback only.

Local ZIP limits and user instructions are in README. No executable add-on or application-wide interception subsystem was added. Latest adaptive policy run passed 17/17 but previously intermittent timing expectations still require repeatable stability work. ZIP 7/7, projects 10/10, inspector 9/9 and release regressions 20/20 passed; browser authorization/lifecycle tests pass. Windows runtime remains unverified.


## Headless CLI and static-site mirror — 1.6.9

The separate CLI now hosts the same download engine without WinUI and supports bounded offline static HTML/CSS mirroring plus discovered-file downloads. This does not change GUI Site Explorer’s review-only behavior or scheduled grabber semantics. It does not implement content-change synchronization, browser-executed pages or simultaneous multi-source mirrors. See [clisyntax.md](../clisyntax.md) for limits, ownership and native-Windows acceptance tasks.
