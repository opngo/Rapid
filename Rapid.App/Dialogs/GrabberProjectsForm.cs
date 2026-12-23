using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;
using static Rapid.App.Dialogs.FormKit;
using System.Globalization;
namespace Rapid.App.Dialogs;

public sealed class GrabberProjectsForm : UserControl, IWindowForm
{
    public string PrimaryText => "Close";
    public string? SecondaryText => null;
    public string? CancelText => null;
    public bool AccentPrimary => false;
    public bool CanPrimary => true;
    public bool CanSecondary => false;
    public GrabberProjectsForm(GrabberProjects service, Func<string[], Task<string[]>> review)
    {
        var list = new ListView { Height = 110, DisplayMemberPath = "Name", SelectionMode = ListViewSelectionMode.Single };
        var name = new TextBox { Header = "Project name", Text = "New project", MaxLength = 100 };
        var url = new TextBox { Header = "Public start URL", PlaceholderText = "https://example.com/files/" };
        var extensions = new TextBox { Header = "Extensions", Text = "pdf,zip" };
        var pages = new NumberBox { Header = "Maximum pages", Minimum = 1, Maximum = 50, Value = 10 };
        var depth = new NumberBox { Header = "Depth", Minimum = 0, Maximum = 3, Value = 1 };
        var next = new TextBox { Header = "Next run (ISO time with UTC offset)", Text = DateTimeOffset.Now.AddHours(1).ToString("yyyy-MM-ddTHH:mm:sszzz") };
        var stop = new TextBox { Header = "Stop after (optional, same ISO format)", PlaceholderText = "2026-12-11T08:00:00-05:00" };
        var repeat = new NumberBox { Header = "Repeat minutes (0 = once; minimum 15)", Minimum = 0, Maximum = 525600, Value = 0 };
        var enabled = new ToggleSwitch { Header = "Enable discovery schedule", IsOn = false };
        var status = Hint(service.LoadWarning ?? "Discovery only. Results wait for review; nothing is downloaded by a scheduled run.");
        var results = new ListView { Height = 170, SelectionMode = ListViewSelectionMode.Multiple };
        GrabberProject? selected = null;
        var save = new Button { Content = "Save project" }; var fresh = new Button { Content = "New" };
        var delete = new Button { Content = "Delete project" }; var refresh = new Button { Content = "Refresh status/results" };
        var run = new Button { Content = "Run saved project now" }; var cancel = new Button { Content = "Stop discovery" };
        var add = new Button { Content = "Review selected links" }; var all = new Button { Content = "Select all results" };
        all.Click += (_, _) => results.SelectAll();
        async Task Load(string? id = null) {
            var items = await service.SnapshotAsync(); list.ItemsSource = items;
            list.SelectedItem = items.FirstOrDefault(p => p.Id == id);
        }
        void Show(GrabberProject? p) {
            selected = p; name.Text = p?.Name ?? "New project"; url.Text = p?.StartUrl ?? ""; extensions.Text = p?.Extensions ?? "pdf,zip";
            pages.Value = p?.MaxPages ?? 10; depth.Value = p?.MaxDepth ?? 1; repeat.Value = p?.RepeatMinutes ?? 0; enabled.IsOn = p?.Enabled ?? false;
            next.Text = (p?.NextRun ?? DateTimeOffset.Now.AddHours(1)).ToString("yyyy-MM-ddTHH:mm:sszzz"); stop.Text = p?.StopAfter?.ToString("yyyy-MM-ddTHH:mm:sszzz") ?? "";
            results.ItemsSource = p?.Pending ?? [];
            status.Text = service.LoadWarning ?? (p is null ? "New project: save to activate. No automatic downloads." : $"{p.Status}\nLast started: {p.LastStarted?.ToLocalTime().ToString("G") ?? "Never"}\nPending: {p.Pending.Length}; reviewed URL memory: {p.Reviewed.Length}/4000 (also character-bounded)");
        }
        list.SelectionChanged += (_, _) => Show(list.SelectedItem as GrabberProject);
        fresh.Click += (_, _) => { list.SelectedItem = null; Show(null); };
        async Task Guard(Func<Task> action) {
            try { await action(); } catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException) { status.Text = ex.Message; }
        }
        save.Click += async (_, _) => await Guard(async () => {
            const string format = "yyyy-MM-ddTHH:mm:sszzz";
            if (!DateTimeOffset.TryParseExact(next.Text, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var when)) throw new ArgumentException("Next run requires ISO time and an explicit offset, for example 2026-12-11T08:00:00-05:00.");
            DateTimeOffset? deadline = null;
            if (!string.IsNullOrWhiteSpace(stop.Text)) { if (!DateTimeOffset.TryParseExact(stop.Text, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) throw new ArgumentException("Invalid stop-after time or missing offset."); deadline = parsed; }
            if (!double.IsFinite(pages.Value) || !double.IsFinite(depth.Value) || !double.IsFinite(repeat.Value) || repeat.Value != Math.Truncate(repeat.Value)) throw new ArgumentException("Enter valid whole-number limits.");
            var p = new GrabberProject { Id = selected?.Id ?? Guid.NewGuid().ToString("N"), Name = name.Text, StartUrl = url.Text, Extensions = extensions.Text, MaxPages = (int)pages.Value, MaxDepth = (int)depth.Value, NextRun = when, StopAfter = deadline, RepeatMinutes = (int)repeat.Value, Enabled = enabled.IsOn };
            await service.SaveProjectAsync(p); await Load(p.Id);
        });
        delete.Click += async (_, _) => await Guard(async () => { if (selected is null) return; await service.DeleteAsync(selected.Id); await Load(); Show(null); });
        refresh.Click += async (_, _) => await Guard(() => Load(selected?.Id));
        run.Click += async (_, _) => await Guard(async () => {
            if (selected is null) throw new ArgumentException("Save and select a project first. Unsaved edits are not run.");
            var p = selected with { NextRun = DateTimeOffset.UtcNow, Enabled = true }; await service.SaveProjectAsync(p);
            status.Text = "Running saved settings. Use Stop discovery to cancel; this window may be closed without stopping the schedule.";
            await service.TickAsync(DateTimeOffset.UtcNow); await Load(p.Id);
        });
        cancel.Click += async (_, _) => await Guard(async () => { await service.CancelActiveAsync(); status.Text = "Cancellation requested. Refresh after discovery stops."; });
        add.Click += async (_, _) => await Guard(async () => {
            if (selected is null || results.SelectedItems.Count == 0) return;
            var id = selected.Id; var added = await review(results.SelectedItems.Cast<string>().ToArray());
            if (added.Length > 0) await service.MarkReviewedAsync(id, added); await Load(id);
        });
        Loaded += async (_, _) => await Guard(() => Load());
        Content = new ScrollViewer { Content = new StackPanel { Spacing = 10, Children = {
            Hint("Saved grabber projects run while Rapid remains open, including in the tray. Once or fixed elapsed-minute repeats use the explicit UTC offset, not a recurring wall-clock/DST rule. Missed periods coalesce into one run. Only discovery is scheduled; downloads require review. Pending/reviewed URLs are stored locally, including query strings: do not schedule private token-bearing URLs. Each list is capped at 65,536 characters; reviewed URLs are remembered up to 4000 per project; this is not content-change synchronization."),
            list, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { fresh, refresh, delete } },
            name, url, extensions, pages, depth, next, stop, repeat, enabled,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { save, run, cancel } }, status, results,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { all, add } }
        } }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }
}
