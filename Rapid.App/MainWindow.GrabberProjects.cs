using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;
using Rapid.App.Dialogs;
namespace Rapid.App;
public sealed partial class MainWindow
{
    private GrabberProjects? _grabberProjects;
    private readonly DispatcherTimer _grabberProjectTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    private void InitializeGrabberProjects()
    {
        _grabberProjects = new GrabberProjects();
        _grabberProjectTimer.Tick += async (_, _) => {
            try { await _grabberProjects.TickAsync(DateTimeOffset.UtcNow); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException) {
                _grabberProjectTimer.Stop(); App.Log("Grabber project scheduler stopped because persistence or cancellation failed: " + ex.GetType().Name);
            }
        };
        _grabberProjectTimer.Start();
    }
    private async void GrabberProjects_Click(object sender, RoutedEventArgs e)
    {
        if (_grabberProjects is null) return;
        var form = new GrabberProjectsForm(_grabberProjects, async urls => {
            var batch = new BatchDownloadDialog(); batch.PrefillLinks(urls);
            if (await ShowInWindowAsync(batch, "Review scheduled discovery results", 560, 400) != ContentDialogResult.Primary) return [];
            ShowActive(); _downloads.AddMany(batch.Urls); return batch.Urls.ToArray();
        });
        await ShowInWindowAsync(form, "Scheduled grabber projects", 780, 800);
    }
}
