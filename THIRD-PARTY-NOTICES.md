# Third-party components

Stretto's Apache-2.0 license applies to its original work. It does not replace
the licenses of Microsoft runtimes, SDK components or optional media tools.

The self-contained Windows installer includes the .NET runtime, Windows App SDK
components and System.Security.Cryptography.ProtectedData. Packaging generates
an exact restored-package/runtime notice inventory at this path and copies the
available upstream license and notice files into `third-party-licenses/`.
The generated inventory also labels build dependencies whose notices are
included conservatively; their inclusion does not mean every SDK binary ships.

Windows App SDK components use their supplied Microsoft license terms; they
must not be described collectively as MIT. The .NET runtime and ProtectedData
package have their own accompanying MIT and third-party notices.

ffmpeg and yt-dlp are optional, separately obtained tools, not installer payloads.
Their executables and dependencies retain their upstream terms.

## Native BitTorrent

Rapid 1.6.9 uses MonoTorrent 3.0.2 and its managed dependencies in process. MonoTorrent is MIT-licensed; its upstream license is retained at `third-party-licenses/MonoTorrent-LICENSE.txt`. See https://github.com/alanmcgovern/monotorrent. Packaging generates the exact restored transitive-package notice inventory; it does not relicense these libraries under Apache-2.0.

## Departure Mono (website font)

Departure Mono by Helena Zhang and Tobias Fried is self-hosted in `website/assets/fonts/DepartureMono-Regular.woff2` under the MIT License. The full license is retained at `website/assets/fonts/DepartureMono-LICENSE.txt`. Project: https://departuremono.com/ and https://github.com/rektdeckard/departure-mono. The font is not modified. Website ownership credit to Opngo does not replace this attribution or upstream Rapid/Stretto notices.

## Fluent System Icons (Settings vectors)

Settings page and option icons use an unmodified subset of Microsoft Fluent System Icons from `@fluentui/svg-icons` 1.1.348, under the MIT License. Copyright Microsoft Corporation. Source: https://github.com/microsoft/fluentui-system-icons. Original SVGs are retained in `Rapid.App/Assets/SettingsIcons/`; `tools/build-settings-icons.py` translates path data to native WinUI geometry without a runtime dependency. Full license: `third-party-licenses/Fluent-System-Icons-LICENSE.txt`, also retained by installer packaging.

## Modern setup runtime

The self-contained WPF setup and installed maintenance host also include the Microsoft Windows Desktop/.NET runtime. Packaging retains the runtime package's actual LICENSE and NuGet metadata alongside the existing .NET/WinUI inventory. WPF/.NET licensing does not change the separate Windows App SDK terms. The NSIS engine remains internally bundled; see the generated exact inventory in a built installer payload.
