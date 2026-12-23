# Rapid privacy notice

Updated December 10, 2026. This notice covers the free Rapid desktop app, its bundled browser extensions and the project website.

## Data stays on your computer

Rapid has no hosted user accounts, advertising, analytics service or automatic crash-reporting service. It does not send your download history to its developer.

The desktop app stores settings, queues, download URLs, filenames, progress and diagnostic logs locally. Saved website logins and saved proxy passwords are protected using Windows encryption for your Windows user account. A pairing token and approved-extension list allow the browser extension to communicate with the app. Download URLs may contain private or temporary access tokens, so treat stored history and exported download lists as private.

The EXE version stores app data under your local application-data folder in `Rapid`. The MSIX version uses its Windows-managed local app-data folder. Downloaded files are saved to the folders you choose. Optional helper programs and the MSIX version's stable extension copy are stored in app data.

## Browser extension permissions

The extension observes downloads and selected network requests to recognize downloadable files and media. Broad website access lets it work across download hosts rather than a fixed list of sites. Cookie permission lets it pass the session cookies needed for a download you send to Rapid. Context-menu and active-tab permissions support sending links, images and media from the current page. Notifications report handoff status; scripting supports extracting links/media when requested.

When you send a download, the extension can pass its URL, suggested filename, size/type, page title, referring page, cookies, user agent and relevant request headers to the local Rapid app. The connection uses the loopback address on your computer and a pairing token. The app then contacts the download server, using the request context needed to fetch the file. Session cookies, passwords and authorization headers are excluded from saved/exported download entries.

Detected-media information and recent request metadata are stored locally by the extension. Chromium uses session storage for temporary information; shared extension code can use local storage when a browser has no session-storage API. The recent-request history is bounded and ignores expired records. The extension does not send browsing history to a Rapid-operated server.

You can switch monitoring off in the extension or app, exclude sites, revoke paired extensions in Settings, or remove the extension. POST and unrecognized browser requests remain with the browser. Some single-use or browser-protected downloads cannot be fetched again by an external app; use the browser for those downloads.

## Network requests and optional features

- Native torrents contact trackers, DHT nodes (when enabled), and torrent peers; your IP address and torrent identity can be visible. Pieces are uploaded to peers while downloading; uploading stops at completion. Resume and metadata caches are stored locally. Torrent sockets are direct and do not inherit HTTP proxy routing; manual proxy configurations are refused.
- Downloads contact the sites you select, which receive normal connection information such as your IP address and any request credentials needed for that download.
- In builds with a configured GitHub release channel, the EXE version's update checks contact GitHub for Rapid release information and include the app version. Automatic update checking can be turned off in Settings. This pre-release build has no GitHub update channel configured. MSIX installations use their installation source for updates instead of Rapid's GitHub check.
- Installing optional yt-dlp or ffmpeg components downloads files from their configured GitHub/Gyan sources. Video extraction and conversion use those external programs; site extraction can contact the selected video service.
- Clipboard monitoring is optional and off by default. When enabled, Rapid checks clipboard text for download links locally.
- An antivirus scanner or a program configured as a completion action runs only according to your settings. Those programs have their own behavior and privacy policies.

## Reports, retention and removal

If you visit an upstream GitHub repository or a copy hosted on GitHub Pages, GitHub processes those interactions
under its [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).
The project website adds no advertising, analytics or tracking scripts. GitHub
issue reports are public; review their contents before posting. Visiting the
website is separate from running the desktop app and does not cause the app to
upload its history.

Diagnostics are copied or shared only when you choose to do so. Logs can contain download URLs, filenames, paths and error details. Review diagnostic text and exported lists before sharing them publicly.

Removing a download entry does not remove its file unless you choose that option. Uninstalling the EXE preserves settings/tools unless you explicitly choose and confirm permanent app-data deletion. That option also deletes any files you manually saved inside the Rapid app-data directory. Windows normally removes the MSIX app-data folder on uninstall. Files saved outside app data remain where you saved them. Removing a browser extension removes its extension storage according to the browser's rules.

For questions, use the support contact on the page where you obtained Rapid. Do not post passwords, cookies, pairing tokens or private download URLs in a public report.

## Optional integrations and portable storage

Third-party GitHub/Hugging Face mirror routing is disabled by default and has no bundled proxy list. Configured mirrors can observe public URLs, IP addresses and requested file ranges and may supply modified bytes. Requests carrying query strings, custom headers, cookies, referrers or configured credentials bypass these mirrors. Manual latency refresh sends only HTTPS HEAD requests to configured origins; no automatic benchmark runs. Verify publisher checksums independently.

Optional arXiv parsing contacts arxiv.org/export.arxiv.org for the paper requested, its metadata and optional source/citation files. No paper title is fabricated when metadata fails.

A YouTube cookies.txt file is imported only by explicit file selection. Its path is saved in settings and supplied to yt-dlp, including metadata probes. The original file is not deleted by Clear and may be updated by yt-dlp. Cookies may grant access to an account; protect the plaintext file and do not share it. Rapid does not silently read browser cookie databases.

The headless CLI runs the existing core engine independently of the GUI. Its per-session journals under `cli-sessions/` record URLs (including potentially secret query strings), names, output paths, progress and failure messages. Protect those files and do not share raw journals publicly. CLI writes do not replace the GUI download list. The app reads journals to show read-only live jobs; it does not own or remotely control their transfers. There is no automatic journal retention deletion. Same-user filesystem access is the trust boundary; no network management endpoint is opened. The explicitly retained legacy PowerShell GUI-control adapter still uses the local command directory with the data folder’s permissions. Installing the command explicitly adds a per-user launcher folder to PATH; remove it from PATH and delete `%LOCALAPPDATA%\RapidCommand` to uninstall the launcher. See [clisyntax.md](clisyntax.md).

Switching to portable storage is explicit, takes effect after restart, copies app data and retains the source/previous destination backup. Protect every copy: settings, pairing information and sign-ins are sensitive. Machine-protected sign-ins may not function on another PC. Downloaded payloads stay at their original locations; external runtime/cookie paths are not rewritten automatically.


## Public site commands

CLI `mirror` and `discover` contact only the explicitly selected public origin within documented robots/scope/network limits. They do not execute scripts during crawling, submit forms, load browser cookie databases or obtain private server data. Site transfers use an isolated public-IP-pinned client without cookies, saved credentials or proxy routes. Raw `get` uses ordinary engine network preferences and is not restricted to public destinations. Offline mirrors can retain scripts, URLs and content; opening them in a browser can execute downloaded scripts and make network requests. They are not sandboxes or guaranteed network-independent archives. URLs, filenames and downloaded HTML can contain private information; protect the output as well as the journals. Do not migrate/delete shared data while any CLI owner is running.
