using Rapid.Core;
namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunDownloadOrderingTests(Runner runner)
    {
        var date = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        DownloadItem Item(string id, string name, int days, long? size) => new() { Id = id, Url = "https://example.com/" + name, Name = name, TargetDirectory = ".", RestoredAt = date.AddDays(days), TotalBytes = size };
        await runner.Run("table newest oldest use recorded added dates not insertion order", () => {
            var a = Item("a", "old.zip", 0, 5); var b = Item("b", "new.zip", 3, 10); var c = Item("c", "middle.zip", 1, 1);
            Assert.Equal("bca", string.Concat(DownloadOrdering.Apply([a,b,c], "Newest").Select(i => i.Id)), "newest");
            Assert.Equal("acb", string.Concat(DownloadOrdering.Apply([b,c,a], "Oldest").Select(i => i.Id)), "oldest"); return Task.CompletedTask;
        });
        await runner.Run("table size order places unknown last in both directions including zero", () => {
            var a = Item("a", "a", 0, null); var b = Item("b", "b", 0, 100); var c = Item("c", "c", 0, 0); var d = Item("d", "d", 0, 2);
            Assert.Equal("bdca", string.Concat(DownloadOrdering.Apply([a,b,c,d], "Size").Select(i => i.Id)), "largest first");
            Assert.Equal("cdba", string.Concat(DownloadOrdering.Apply([a,b,c,d], "Smallest").Select(i => i.Id)), "smallest first"); return Task.CompletedTask;
        });
        await runner.Run("table name sort reversible and ties stable across input reorder", () => {
            var a = Item("a", "alpha", 0, 1); var b = Item("b", "BETA", 0, 1); var c = Item("c", "Alpha", 0, 1);
            Assert.Equal("acb", string.Concat(DownloadOrdering.Apply([b,c,a], "Name").Select(i => i.Id)), "case insensitive stable tie");
            Assert.Equal("bac", string.Concat(DownloadOrdering.Apply([c,a,b], "NameDescending").Select(i => i.Id)), "descending with deterministic tie"); return Task.CompletedTask;
        });
        await runner.Run("table column toggles match menu keys and invalid settings fall back", () => {
            foreach (var (column, first, second) in new[] { ("Date", "Newest", "Oldest"), ("Size", "Size", "Smallest"), ("Name", "Name", "NameDescending"), ("Type", "Type", "TypeDescending") }) {
                Assert.Equal(second, DownloadOrdering.ToggleColumn(column, first), "reverse " + column); Assert.Equal(first, DownloadOrdering.ToggleColumn(column, second), "restore " + column);
            }
            Assert.Equal("Newest", DownloadOrdering.Normalize("invalid"), "legacy/invalid fallback"); return Task.CompletedTask;
        });
        await runner.Run("table ordering composes with filtering and updates when metadata changes", () => {
            var a = Item("a", "keep-a.zip", 0, null); var b = Item("b", "keep-b.zip", 1, 100); var c = Item("c", "skip.zip", 2, 500);
            var input = new[] { a,b,c }; var filtered = input.Where(i => i.Name.StartsWith("keep"));
            Assert.Equal("ba", string.Concat(DownloadOrdering.Apply(filtered, "Size").Select(i => i.Id)), "filtered ordering");
            a.TotalBytes = 200; Assert.Equal("ab", string.Concat(DownloadOrdering.Apply(filtered, "Size").Select(i => i.Id)), "new metadata changes order");
            Assert.True(ReferenceEquals(a, DownloadOrdering.Apply(filtered, "Size").First()), "model identity retained"); return Task.CompletedTask;
        });
    }
}
