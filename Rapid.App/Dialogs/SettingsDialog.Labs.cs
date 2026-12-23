using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Rapid.App.Dialogs.FormKit;
namespace Rapid.App.Dialogs;
public sealed partial class SettingsDialog
{
    private IEnumerable<UIElement> BuildExperimental()
    {
        yield return GroupTitle("Transfer experiments");
        yield return Card(Row("Adaptive connection tuning", "Starts with up to four connections and probes higher counts while they help. Retires unhelpful workers and backs off on server refusal. Applies to newly started native HTTP transfers; range support is required. Off uses the configured fixed ceiling, not single-connection mode.", _gentle));
        yield return Hint("Native HTTP already splits unfinished ranges dynamically and uses pooled HTTP connections where the server allows. No additional login is deliberately repeated for every block, but server policy can force reconnects. No fixed speed multiplier is guaranteed. Two adaptive-policy timing tests remain unresolved; turn this off if tuning is unstable.");
        yield return GroupTitle("Available experimental tools");
        yield return Hint("Plus → ZIP explorer inspects a local ZIP or a compatible public HTTPS ZIP, then extracts/downloads selected entries into a new folder with path, size and CRC checks. Remote mode needs exact ranges and a strong ETag; it refuses redirects and full-download fallback. Extension Options also offers opt-in video buttons; scheduled grabber projects remain review-only.");
        yield return GroupTitle("Checksum manifest import");
        yield return Hint("Experimental: Details → Integrity → Import checksum list loads a bounded local UTF-8 GNU/BSD checksum file and matches the completed file’s exact basename. It fills the expected digest only; Calculate / verify remains explicit. Duplicate names, unsafe paths, unsupported lines and oversized manifests are refused. No files named in the manifest are opened. A matching digest is not proof of publisher identity or a malware verdict.");
        yield return GroupTitle("Planned, not enabled");
        yield return Hint("Simultaneous mirror sources are not implemented. Existing mirrors are fallback routes, not parallel sources; they require validated entity identity before simultaneous ranges can safely be combined. Bounded static discovery is available from Plus → Site Explorer / HTML spider; scheduled discovery projects are available from the same Plus menu, while application-wide interception remains unimplemented; the browser extension cannot capture arbitrary applications or protected media.");
    }
    private IEnumerable<UIElement> BuildAbout()
    {
        yield return GroupTitle("Rapid Download Manager");
        yield return Hint($"Version {Rapid.App.Services.Updates.CurrentText} · By Opngo");
        yield return new HyperlinkButton { Content = "Opngo on GitHub", NavigateUri = new Uri("https://github.com/opngo") };
        yield return Hint("A native Windows download manager built with WinUI 3 and .NET 10. Derived from Stretto Download Manager; upstream copyright and Apache-2.0 attribution are retained in LICENSE and NOTICE.");
        yield return PushButton("Licenses and release information", (_, _) => AboutRequested?.Invoke());
    }
}
