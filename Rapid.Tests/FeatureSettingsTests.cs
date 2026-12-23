using Rapid.Core;
using System.Text.Json;

namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunFeatureSettingsTests(Runner runner)
    {
        await runner.Run("MP3 extraction passes audio-only process arguments and reads the final MP3 path", async () => {
            using var folder = new TempFolder();
            var result = await FixtureYtDlp().DownloadAsync("https://rapid.invalid/yt-dlp-fixture/audio", folder.Path, audioOnlyMp3: true);
            Assert.Equal(".mp3", Path.GetExtension(result), "postprocessed result path");
            Assert.Equal("audio", File.ReadAllText(result), "actual child-process output, not guessed video filename");
        });
        await runner.Run("conversion menus match actual file families", () => {
            var audio = ConversionCatalog.ForFile("music.mp3");
            Assert.True(audio.Contains(ConversionTarget.Flac) && audio.Contains(ConversionTarget.Opus), "audio alternatives");
            Assert.False(audio.Contains(ConversionTarget.Mp4) || audio.Contains(ConversionTarget.Png), "no video/image actions for audio");
            Assert.True(ConversionCatalog.ForFile("clip.webm").Contains(ConversionTarget.Mp3), "extract video audio");
            Assert.True(ConversionCatalog.ForFile("photo.PNG").Contains(ConversionTarget.Webp), "case-insensitive images");
            Assert.False(ConversionCatalog.ForFile("photo.png").Contains(ConversionTarget.Mp3), "no audio from image");
            Assert.True(ConversionCatalog.ForFile("paper.pdf").SequenceEqual(new[] { ConversionTarget.Zip, ConversionTarget.Gzip }), "real compression, not pretend document transcoding");
            Assert.Equal(0, ConversionCatalog.ForFile("program.exe").Count, "no unsupported executable conversions");
            return Task.CompletedTask;
        });
        await runner.Run("native compression roundtrips without touching the original", async () => {
            using var folder = new TempFolder();
            var input = Path.Combine(folder.Path, "notes.txt"); var bytes = System.Text.Encoding.UTF8.GetBytes(new string('x', 4000));
            await File.WriteAllBytesAsync(input, bytes);
            var converter = new MediaConverter("not-needed-for-native-compression");
            var gzip = await converter.ConvertAsync(input, ConversionTarget.Gzip);
            var restored = await converter.ConvertAsync(gzip, ConversionTarget.Gunzip);
            Assert.True(File.ReadAllBytes(restored).SequenceEqual(bytes), "GZip roundtrip");
            Assert.True(restored != input && File.ReadAllBytes(input).SequenceEqual(bytes), "existing input preserved");
            var zip = await converter.ConvertAsync(input, ConversionTarget.Zip);
            using var archive = System.IO.Compression.ZipFile.OpenRead(zip);
            Assert.Equal("notes.txt", archive.Entries.Single().Name, "safe archive entry");
            using var stream = archive.Entries.Single().Open(); using var copy = new MemoryStream(); await stream.CopyToAsync(copy);
            Assert.True(copy.ToArray().SequenceEqual(bytes), "ZIP roundtrip");
        });
        await runner.Run("cancelled compression removes only its partial output", async () => {
            using var folder = new TempFolder(); var input = Path.Combine(folder.Path, "notes.txt"); await File.WriteAllTextAsync(input, "original");
            using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
            try { await new MediaConverter().ConvertAsync(input, ConversionTarget.Gzip, ct: cancellation.Token); }
            catch (OperationCanceledException) { }
            Assert.True(File.Exists(input) && Directory.GetFiles(folder.Path).Length == 1, "no partial output or input loss");
        });
        await runner.Run("YouTube MP3 uses audio extraction and survives list restoration", () => {
            var args = MediaPreferences.Mp3Arguments;
            Assert.True(args.Contains("--extract-audio") && args.Contains("--audio-format") && args.Contains("mp3") && args.Contains("bestaudio/best"), "actual audio conversion switches");
            var item = new DownloadItem { Url = "https://example.test/watch", TargetDirectory = "downloads", IsSiteVideo = true, AudioOnlyMp3 = true };
            var entry = DownloadStore.ToEntries(new[] { item }).Single();
            var stored = JsonSerializer.Deserialize<DownloadStore.Entry>(JsonSerializer.Serialize(entry))!;
            Assert.True(stored.AudioOnlyMp3 && stored.IsSiteVideo, "persist extraction intent");
            var old = DownloadStore.Directory;
            try {
                DownloadStore.Directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
                var service = new DownloadService(new AppSettings { StartAutomatically = false });
                service.Import(new[] { stored });
                Assert.True(service.Items.Single().AudioOnlyMp3, "restore extraction intent");
            } finally { DownloadStore.Directory = old; }
            return Task.CompletedTask;
        });
        await runner.Run("redistribution floor applies safe lower and upper bounds", () => {
            Assert.Equal(512 * 1024L, SegmentedDownloader.RedistributionFloor(512), "configured split threshold");
            Assert.Equal(256 * 1024L, SegmentedDownloader.RedistributionFloor(-1), "safe floor above buffers");
            Assert.Equal(65536 * 1024L, SegmentedDownloader.RedistributionFloor(int.MaxValue), "no overflow");
            return Task.CompletedTask;
        });
        await runner.Run("media defaults become allowlisted yt-dlp arguments", () => {
            var settings = new AppSettings { VideoQuality = 1080, VideoCodec = "h264", AudioQuality = "192K", EmbedMetadata = true, EmbedChapters = false };
            var args = MediaPreferences.Arguments(settings, false, true);
            Assert.True(args.Contains("bestvideo[height<=1080]+bestaudio/best[height<=1080]"), "quality ceiling");
            Assert.True(args.Contains("vcodec:h264") && args.Contains("192K"), "codec/audio preferences");
            Assert.True(args.Contains("--embed-metadata") && args.Contains("--no-embed-chapters"), "embedding switches");
            return Task.CompletedTask;
        });
        await runner.Run("explicit media choices override defaults and probes only receive cookies", () => {
            var settings = new AppSettings { VideoQuality = 720, VideoCodec = "av1", YtCookieFile = Path.GetFullPath("cookies.txt") };
            var exact = MediaPreferences.Arguments(settings, true, true);
            Assert.False(exact.Contains("-f") || exact.Contains("-S"), "no override of explicit source format");
            var probe = MediaPreferences.Arguments(settings, false, false);
            Assert.Equal(2, probe.Count, "only cookie switch and path for metadata");
            Assert.Equal("--cookies", probe[0], "cookie import explicit");
            return Task.CompletedTask;
        });
        await runner.Run("format picker respects height before codec preference", () => {
            var formats = new[] { new MediaFormat { Id = "4k", Height = 2160, VideoCodec = "av01" },
                new MediaFormat { Id = "1080-av1", Height = 1080, VideoCodec = "av01" }, new MediaFormat { Id = "1080-avc", Height = 1080, VideoCodec = "avc1" } };
            Assert.Equal("1080-avc", MediaPreferences.Preferred(formats, new AppSettings { VideoQuality = 1080, VideoCodec = "h264" })!.Id, "capped preferred format");
            Assert.Equal("4k", MediaPreferences.Preferred(formats, new AppSettings())!.Id, "highest default");
            return Task.CompletedTask;
        });
        await runner.Run("arxiv recognizes modern legacy and versioned official links only", () => {
            Assert.Equal("2312.12345v2", ArxivLinks.Id("https://arxiv.org/abs/2312.12345v2"), "abs");
            Assert.Equal("hep-th/9901001", ArxivLinks.Id("https://arxiv.org/pdf/hep-th/9901001.pdf"), "legacy");
            Assert.Equal("2312.12345", ArxivLinks.Id("2312.12345"), "bare ID");
            Assert.True(ArxivLinks.Id("https://evil.test/abs/2312.12345") is null && ArxivLinks.Id("not-a-paper") is null, "host/input validation");
            return Task.CompletedTask;
        });
        await runner.Run("arxiv title uses actual Atom entry and rejects external entities", () => {
            Assert.Equal("A useful paper", ArxivLinks.TitleFromAtom("<feed xmlns='http://www.w3.org/2005/Atom'><title>feed</title><entry><title>A\n useful paper</title></entry></feed>"), "normalized paper title");
            var rejected = false; try { ArxivLinks.TitleFromAtom("<!DOCTYPE a [<!ENTITY x SYSTEM 'file:///private'>]><feed>&x;</feed>"); } catch (System.Xml.XmlException) { rejected = true; }
            Assert.True(rejected, "DTD prohibited"); return Task.CompletedTask;
        });
        await runner.Run("arxiv source citation defaults add real separate paused tasks", () => {
            var service = new DownloadService(new AppSettings { ParseArxiv = true, ArxivSource = true, ArxivBibtex = true, StartAutomatically = false });
            var item = service.Add("https://arxiv.org/abs/2312.12345");
            Assert.Equal("https://arxiv.org/pdf/2312.12345", item.Url, "canonical PDF");
            Assert.Equal(3, service.Items.Count, "PDF/source/BibTeX tasks");
            Assert.True(service.Items.Any(i => i.Url.EndsWith("/src/2312.12345")) && service.Items.Any(i => i.Name.EndsWith(".bib")), "companion endpoints");
            Assert.True(service.Items.All(i => !i.IsRunning), "respect add-for-later");
            service.Add("2312.54321", service.OptionsFromSettings(false) with { ArxivSource = false, ArxivBibtex = false });
            Assert.Equal(4, service.Items.Count, "per-draft overrides suppress companions");
            return Task.CompletedTask;
        });
        await runner.Run("mirror candidates are opt-in ordered HTTPS and end with direct", () => {
            var old = DownloadStore.Directory; var temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()); DownloadStore.Directory = temp;
            try {
                var item = new DownloadItem { Url = "https://github.com/a/b/releases/download/v1/file.zip", TargetDirectory = temp };
                var settings = new AppSettings { GithubProxySites = "https://mirror.test/\nhttp://insecure.test\nhttps://other.test/", GithubAcceleration = true };
                var routes = SiteAcceleration.Candidates(item, settings);
                Assert.Equal(3, routes.Count, "two secure mirrors and direct");
                Assert.Equal("https://mirror.test/" + item.Url, routes[0], "prefix mirror");
                Assert.Equal(item.Url, routes[^1], "direct fallback");
                settings.GithubAcceleration = false; Assert.Equal(1, SiteAcceleration.Candidates(item, settings).Count, "opt-in only");
                settings.HuggingFaceAcceleration = true; settings.HuggingFaceProxySites = "https://hf-mirror.test";
                item.Url = "https://huggingface.co/org/repo/resolve/main/model.bin";
                Assert.Equal("https://hf-mirror.test/org/repo/resolve/main/model.bin", SiteAcceleration.Candidates(item, settings)[0], "HF path-preserving mirror");
            } finally { DownloadStore.Directory = old; }
            return Task.CompletedTask;
        });
        await runner.Run("mirror routing bypasses authenticated and signed downloads", () => {
            var settings = new AppSettings { GithubAcceleration = true, GithubProxySites = "https://mirror.test" };
            var item = new DownloadItem { Url = "https://github.com/a/b/releases/download/v1/f.zip?token=secret", TargetDirectory = "." };
            Assert.Equal(1, SiteAcceleration.Candidates(item, settings).Count, "query not disclosed");
            item.Url = item.Url.Split('?')[0]; item.Cookie = "session=secret";
            Assert.Equal(1, SiteAcceleration.Candidates(item, settings).Count, "cookie not forwarded");
            item.Cookie = null; item.Headers = new Dictionary<string,string> { ["Authorization"] = "secret" };
            Assert.Equal(1, SiteAcceleration.Candidates(item, settings).Count, "headers not forwarded");
            return Task.CompletedTask;
        });
        await runner.Run("portable migration keeps source and backs up prior destination", () => {
            var temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()); var source = Path.Combine(temp, "from"); var target = Path.Combine(temp, "to");
            try {
                Directory.CreateDirectory(source); Directory.CreateDirectory(target);
                File.WriteAllText(Path.Combine(source, "settings.json"), "current"); File.WriteAllText(Path.Combine(target, "settings.json"), "old");
                Directory.CreateDirectory(Path.Combine(source, "commands")); File.WriteAllText(Path.Combine(source, "commands", "pending"), "do not replay");
                PortableStorage.CopyForMigration(source, target);
                Assert.Equal("current", File.ReadAllText(Path.Combine(target, "settings.json")), "migrated");
                Assert.True(File.Exists(Path.Combine(source, "settings.json")), "source retained");
                Assert.True(Directory.GetDirectories(temp, "to.backup-*").Length == 1, "prior destination backed up");
                Assert.False(Directory.Exists(Path.Combine(target, "commands")), "no command replay");
                var rejected = false; try { PortableStorage.CopyForMigration(source, Path.Combine(source, "nested")); } catch (IOException) { rejected = true; }
                Assert.True(rejected, "nested directories blocked");
            } finally { Directory.Delete(temp, true); }
            return Task.CompletedTask;
        });
        await runner.Run("new feature preferences roundtrip and network helpers stay opt-in", () => {
            var settings = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(new AppSettings { VideoQuality = 720, EmbedChapters = false, MinimumRedistributionKiB = 512, NotificationStyle = "In-app", CompletionSound = true, ToolDirectory = "custom" }))!;
            Assert.Equal(720, settings.VideoQuality, "video preference"); Assert.Equal(512, settings.MinimumRedistributionKiB, "redistribution preference");
            Assert.Equal("In-app", settings.NotificationStyle, "notification style"); Assert.True(settings.CompletionSound && !settings.EmbedChapters, "toggle persistence");
            Assert.False(settings.GithubAcceleration || settings.HuggingFaceAcceleration || settings.ParseArxiv, "no silent new network routes");
            return Task.CompletedTask;
        });
    }
}
