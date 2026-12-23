# Rapid Windows Setup EXE

Use PowerShell 7.2+ on Windows with .NET 10, the Windows/WinUI SDK prerequisites and NSIS 3 installed:

```powershell
winget install --id NSIS.NSIS -e
# Reopen PowerShell if needed, then from the source root:
.\Build-Installer.ps1
.\Build-Installer.ps1 -Install
```

The default creates a self-contained modern WPF setup `.exe`, with a private NSIS engine embedded inside, under `artifacts/<version>/`, plus SHA-256 checksums. No MSIX certificate import is needed. Code signing is optional using `-CertificateThumbprint $thumbprint`; unsigned installers can show Windows publisher/SmartScreen warnings or be blocked by device policy. Scripts do not disable those protections.

Setup installs for the current user into `%LOCALAPPDATA%\Programs\Rapid`, adds a Start-menu shortcut, registers `rapid:`, and creates a Windows Installed apps entry and uninstaller. It bundles .NET and Windows App SDK runtimes and retains required dependency notices. No service, administrator elevation or automatic startup opt-in is added. ffmpeg/yt-dlp remain optional tools.

Close Rapid before upgrading or uninstalling. The downloaded Setup EXE and the backend uninstaller accept `/S` for silent operation. The fixed install directory keeps uninstall ownership predictable. Downloaded files and `%LOCALAPPDATA%\Rapid` settings/history are retained during uninstall. No MSI is produced.

`Build-Installer.ps1 -Install -Silent` builds and silently installs. To run an existing Setup EXE use `Install-Rapid.ps1 -PackagePath <path-to-setup.exe>`. Failed builds keep staging for diagnosis; successful builds remove it unless `-KeepStaging` is set.

The lower-level `installer/build-packages.ps1` also defaults to EXE. Its legacy `-Format Msix`/`Both` modes and MSIX testing helpers are optional compatibility tooling, not used by the main EXE flow. MSIX and EXE settings locations differ; switching formats does not migrate data automatically. Remove an old installed MSIX before using the EXE distribution to avoid launching the wrong copy.

Windows Setup compilation and installation still require native validation. See ../CHANGELOG.md for consolidated change history and validation results.

## Legacy engine wizard artwork (superseded as the default interface)

The following describes the fallback/private NSIS wizard, not the new default setup window.

`rapid.nsi` includes `dark-theme.nsh`: near-black surfaces, light text, lime progress/detail colors, a best-effort native dark titlebar, recursively colored standard controls, custom welcome/finish side artwork and a compact header image. Uses bundled NSIS MUI2/nsDialogs/System functionality and documented Windows APIs; no extra UI plug-in DLL is downloaded. Unsupported dark-titlebar calls are non-fatal. Standard Windows message boxes and shell dialogs still use the OS appearance; this is not an owner-drawn replacement for every Windows surface.

Generated BMP resources and their editable background/preview live in `assets/`; see `assets/README.md` for regeneration. Sidebar previews show artwork only, not a verified Windows installer screenshot. Current display branding is lowercase rapid; install directory, registry keys, executable names and maintenance behavior are unchanged.

Validation: MakeNSIS 3.08 compiled both installer and uninstaller using a tiny dummy payload, without warnings. The compile-only EXE was discarded and is not a runnable rapid release. Repair/update/uninstall/data-deletion logic remains present. Windows runtime checks are still required at 100/150/200% DPI for welcome/finish art fitting, button/radio/checkbox legibility, keyboard navigation, system contrast settings and install/repair/uninstall safety. No actual app payload was built or installed in this environment.


## Modern setup front end (1.6.9)

`Rapid.Setup/` is a native WPF front end, not a recolored NSIS wizard or WebView. It uses a custom resizable dark window, modern typography, local transparent logo, a single action selector, theme-aware focus, high-contrast colors, constrained initial work-area size and scrollable content. Windows 11 corners are best-effort; Windows 10 remains supported. System animation preferences control the short entrance fade and indeterminate activity strip. No fake percentage, speed or timer progress.

The public EXE embeds a signed (when configured) NSIS engine and invokes it silently. Stages are actual preparation/process execution/result verification. Busy setup cannot be cancelled halfway; close/Alt-F4 are blocked until it finishes. Successful install offers Open rapid without launching it automatically. A failed operation is not reported as success; retry or close remains available.

Install/update and repair keep app settings and download destinations. Uninstall removes the entire program directory, including any user files placed inside it. Settings/history and the separate app-data directory are kept by default. Optional deletion warns that **all files in the app-data folder** will be removed and requires a second confirmation. Other download destinations are not touched. No process is force-killed; close rapid from its tray menu first.

Windows Installed apps → Uninstall/Modify opens `%LOCALAPPDATA%\Programs\Rapid\Setup.exe`. That small maintenance host has no embedded payload; it uses the installed `Maintenance.exe` engine to restore bundled files. Before interactive maintenance it relocates itself to a unique Windows temp directory so it does not lock its installed executable during repair/removal. Normal Windows temp cleanup can reclaim that temporary host. `Uninstall.exe` remains the low-level backend, and the registered QuietUninstallString remains available.

Downloaded setup supports `/S`, `--uninstall` and the explicit combination `--uninstall /DELETESETTINGS`. Awaited silent automation must use the downloaded setup or registered QuietUninstallString—not installed interactive `Setup.exe /S` (rejected rather than returning a false success while dispatching another process). Unknown switches and deletion during install/repair are rejected. The modern operation lock prevents concurrent modern windows; a separate backend mutex also serializes direct quiet operations. Backend running-file checks remain in place.

Build order: publish app → publish standalone maintenance host → copy host to payload and retain .NET/WPF notices → compile/sign private NSIS engine → publish public single-file host with embedded engine → sign public host. This avoids circularly embedding the entire installer into itself. .NET/WPF are self-contained; single-file compression reduces size, but the modern host adds distribution size and may extract native runtime files to OS temp. No browser runtime, UI plug-in, network-loaded interface or new elevation requirement is introduced.

Checks performed: WPF XAML/C# build with zero warnings/errors; compressed single-file publication with an inert NSIS fixture; modern-mode NSIS compile for installer/uninstaller; maintenance host checked without embedded engine; 5 portable policy tests; PowerShell parser/failure-report fixtures; structural pipeline/consent checks. **No real application installer was built or installed here.** Native Windows 100/150/200% DPI, high contrast, keyboard, signing, fresh install, update, repair, busy-file failure and both uninstall/data-retention modes remain required acceptance tests.

Setup controls now use 4-DIP corners, matching the app’s restored Fluent control geometry. The 8-DIP window/overlay treatment is unchanged; native Windows checks remain pending.


## Headless CLI and static-site mirror — 1.6.9

The build now publishes `Rapid.Cli` separately to `cli/`, copies `clisyntax.md`, and checks that GUI/CLI ship the same `Rapid.Core.dll`. The Settings PATH launcher targets this bundled executable rather than starting the GUI. Setup checks running CLI owners and retains per-session journals by default; explicit entire-app-data deletion also deletes CLI journals and any downloaded files stored there. Stop all GUI/CLI commands first. Download destinations elsewhere remain untouched. Native Windows active-CLI/update/repair/uninstall acceptance remains pending.


## Optional torrent/magnet associations — 1.6.9

The modern setup window and legacy NSIS page expose independent opt-in .torrent, .magnet-file and magnet:-protocol choices. All start unchecked. The backend flags `/TORRENT`, `/MAGNETFILE`, `/MAGNETPROTOCOL` are passed by the modern UI to its embedded NSIS engine only for selected choices (these are backend flags, not public modern-bootstrapper arguments). Registration is HKCU-only, with OpenWithProgids, RegisteredApplications/capabilities, quoted commands and `Assets\FileTypes\rapid-file.ico`. The file icon comes from the supplied artwork; the app/installer logo is unchanged.

Existing defaults/UserChoice are not replaced. Windows Default apps or Open with may still require an explicit user choice, and the current default determines Explorer's displayed icon. Repair/update unchecked choices preserve earlier registration. Uninstall removes Rapid's Open with/capabilities entries and checks owned open commands before deleting ProgIDs/protocols. Shell association-change notifications refresh Explorer where possible. No generic HTTP/HTTPS takeover.

Actual Windows registry/default-app selection, current-user relay cold/warm activation, Explorer icon-cache and uninstall checks remain required. A compiled dummy-payload NSIS fixture is only a syntax/build test, not a distributable installer or proof of native integration.
