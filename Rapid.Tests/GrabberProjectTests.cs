using Rapid.Core;
using System.Text.Json;
namespace Rapid.Tests;
public static partial class Program
{
    private static GrabberProject Project(DateTimeOffset now) => new() { Name = "Fixtures", StartUrl = "https://example.com/files/", NextRun = now, Enabled = true };
    private static async Task RunGrabberProjectTests(Runner runner)
    {
        await runner.Run("grabber once schedule persists claim and pending discovery without downloading", async () => {
            using var folder = new TempFolder(); var path = Path.Combine(folder.Path, "projects.json"); var now = DateTimeOffset.UtcNow; var calls = 0;
            using (var projects = new GrabberProjects(path, (options, token) => { calls++; return Task.FromResult(new SiteExplorerResult(["https://example.com/files/a.pdf"], 1, [])); })) {
                await projects.SaveProjectAsync(Project(now)); await projects.TickAsync(now); await projects.TickAsync(now.AddHours(1));
                Assert.Equal(1, calls, "once only");
            }
            using var restored = new GrabberProjects(path);
            var p = (await restored.SnapshotAsync()).Single(); Assert.False(p.Enabled, "once disabled durably before request"); Assert.Equal(1, p.Pending.Length, "results durable"); Assert.True(p.LastStarted is not null && p.LastFinished is not null, "run timestamps");
        });
        await runner.Run("grabber repeat coalesces missed periods and uses elapsed time offsets", async () => {
            using var folder = new TempFolder(); var now = DateTimeOffset.Parse("2026-11-01T01:30:00-04:00"); var calls = 0;
            using var projects = new GrabberProjects(Path.Combine(folder.Path, "p.json"), (_, _) => { calls++; return Task.FromResult(new SiteExplorerResult([], 0, [])); });
            await projects.SaveProjectAsync(Project(now) with { RepeatMinutes = 60 });
            await projects.TickAsync(now.AddHours(10)); await projects.TickAsync(now.AddHours(10));
            var p = (await projects.SnapshotAsync()).Single(); Assert.Equal(1, calls, "no replay backlog"); Assert.Equal(now.AddHours(11), p.NextRun, "next measured from actual claim");
        });
        await runner.Run("grabber pending and reviewed links deduplicate across periodic discovery", async () => {
            using var folder = new TempFolder(); var now = DateTimeOffset.UtcNow;
            using var projects = new GrabberProjects(Path.Combine(folder.Path, "p.json"), (_, _) => Task.FromResult(new SiteExplorerResult(["https://example.com/files/a.pdf", "https://example.com/files/a.pdf", "https://example.com/files/b.pdf"], 1, [])));
            var original = Project(now) with { RepeatMinutes = 15 }; await projects.SaveProjectAsync(original); await projects.TickAsync(now);
            Assert.Equal(2, (await projects.SnapshotAsync()).Single().Pending.Length, "unique results");
            await projects.MarkReviewedAsync(original.Id, ["https://example.com/files/a.pdf", "https://evil.test/not-pending"]); await projects.TickAsync(now.AddMinutes(15));
            var p = (await projects.SnapshotAsync()).Single(); Assert.Equal(1, p.Pending.Length, "reviewed URL not requeued"); Assert.Equal(1, p.Reviewed.Length, "cannot acknowledge unobserved URL");
        });
        await runner.Run("grabber excludes overlapping ticks and supports explicit cancellation", async () => {
            using var folder = new TempFolder(); var now = DateTimeOffset.UtcNow; var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var calls = 0;
            using var projects = new GrabberProjects(Path.Combine(folder.Path, "p.json"), async (_, token) => { calls++; started.SetResult(); await Task.Delay(Timeout.Infinite, token); return new([], 0, []); });
            await projects.SaveProjectAsync(Project(now) with { RepeatMinutes = 15 });
            var run = projects.TickAsync(now); await started.Task.WaitAsync(TimeSpan.FromSeconds(2)); await projects.TickAsync(now.AddHours(1));
            Assert.Equal(1, calls, "single active run"); var blocked = false;
            try { await projects.DeleteAsync((await projects.SnapshotAsync()).Single().Id); } catch (InvalidOperationException) { blocked = true; }
            Assert.True(blocked, "no delete while running"); await projects.CancelActiveAsync(); await run.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.True((await projects.SnapshotAsync()).Single().Status.StartsWith("Stopped"), "cancellation retained");
        });
        await runner.Run("grabber errors preserve pending results and do not persist raw network secrets", async () => {
            using var folder = new TempFolder(); var now = DateTimeOffset.UtcNow; var calls = 0; var path = Path.Combine(folder.Path, "p.json");
            using var projects = new GrabberProjects(path, (_, _) => ++calls == 1 ? Task.FromResult(new SiteExplorerResult(["https://example.com/files/a.pdf"], 1, [])) : throw new HttpRequestException("SECRET bearer credential"));
            await projects.SaveProjectAsync(Project(now) with { RepeatMinutes = 15 }); await projects.TickAsync(now); await projects.TickAsync(now.AddMinutes(15));
            Assert.Equal(1, (await projects.SnapshotAsync()).Single().Pending.Length, "old results retained"); Assert.False(File.ReadAllText(path).Contains("SECRET"), "raw failure omitted");
        });
        await runner.Run("grabber malformed store disables mutation without overwriting original", async () => {
            using var folder = new TempFolder(); var path = Path.Combine(folder.Path, "p.json"); File.WriteAllText(path, "[null]");
            using var projects = new GrabberProjects(path); Assert.True(projects.LoadWarning is not null, "visible load warning"); var refused = false;
            try { await projects.SaveProjectAsync(Project(DateTimeOffset.UtcNow)); } catch (InvalidOperationException) { refused = true; }
            Assert.True(refused, "no silent replacement"); Assert.Equal("[null]", File.ReadAllText(path), "preserve corrupted data");
        });
        await runner.Run("grabber interrupted once claim never auto replays and invalid intervals rejected", async () => {
            using var folder = new TempFolder(); var path = Path.Combine(folder.Path, "p.json"); var now = DateTimeOffset.UtcNow;
            File.WriteAllText(path, JsonSerializer.Serialize(new[] { Project(now) with { Enabled = false, Status = "Running" } }));
            using var projects = new GrabberProjects(path, (_, _) => throw new Exception("must not run")); await projects.TickAsync(now.AddHours(1));
            Assert.True((await projects.SnapshotAsync()).Single().Status.Contains("interrupted"), "interrupted claim explained");
            var invalid = false; try { await projects.SaveProjectAsync(Project(now) with { RepeatMinutes = 1 }); } catch (ArgumentException) { invalid = true; }
            Assert.True(invalid, "repeat minimum enforced");
        });
        await runner.Run("grabber expired schedule disables durably and cannot revive on clock rollback", async () => {
            using var folder = new TempFolder(); var now = DateTimeOffset.UtcNow; var calls = 0;
            using var projects = new GrabberProjects(Path.Combine(folder.Path, "p.json"), (_, _) => { calls++; return Task.FromResult(new SiteExplorerResult([], 0, [])); });
            await projects.SaveProjectAsync(Project(now) with { StopAfter = now.AddMinutes(5) });
            await projects.TickAsync(now.AddMinutes(10)); await projects.TickAsync(now);
            Assert.Equal(0, calls, "expired schedule never runs"); Assert.False((await projects.SnapshotAsync()).Single().Enabled, "expiry durable");
        });
        await runner.Run("grabber failed persistence does not activate an unsaved schedule", async () => {
            using var folder = new TempFolder(); var path = Path.Combine(folder.Path, "directory"); Directory.CreateDirectory(path);
            using var projects = new GrabberProjects(path); var refused = false;
            try { await projects.SaveProjectAsync(Project(DateTimeOffset.UtcNow)); } catch (IOException) { refused = true; } catch (UnauthorizedAccessException) { refused = true; }
            Assert.True(refused, "failed write surfaced"); Assert.Equal(0, (await projects.SnapshotAsync()).Length, "in-memory schedule not committed"); Assert.False(File.Exists(path + ".tmp"), "temporary file removed");
        });
        await runner.Run("grabber stop deadline cancels active discovery and disables future repeat", async () => {
            using var folder = new TempFolder(); var now = DateTimeOffset.UtcNow;
            using var projects = new GrabberProjects(Path.Combine(folder.Path, "p.json"), async (_, token) => { await Task.Delay(5000, token); return new([], 0, []); });
            await projects.SaveProjectAsync(Project(now) with { RepeatMinutes = 15, StopAfter = now.AddMilliseconds(100) });
            await projects.TickAsync(now).WaitAsync(TimeSpan.FromSeconds(2)); var p = (await projects.SnapshotAsync()).Single();
            Assert.False(p.Enabled, "future repeat beyond deadline disabled"); Assert.True(p.Status.StartsWith("Stopped"), "active deadline cancels");
        });
    }
}
