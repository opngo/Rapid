using Microsoft.UI.Xaml.Controls;
using Rapid.App.Dialogs;

namespace Rapid.App;

public sealed partial class MainWindow
{
    private async void ZipExplorer_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        await ShowInWindowAsync(new ZipExplorerForm(_windowHandle), "ZIP explorer · Experimental", 760, 780);
    }

    private async void SiteExplorer_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        var explorer = new SiteExplorerForm();
        if (await ShowInWindowAsync(explorer, "Site Explorer / HTML spider", 760, 760) != ContentDialogResult.Primary) return;
        var batch = new BatchDownloadDialog(); batch.PrefillLinks(explorer.SelectedUrls);
        if (await ShowInWindowAsync(batch, "Review discovered links", 560, 400) != ContentDialogResult.Primary) return;
        ShowActive(); _downloads.AddMany(batch.Urls);
    }

    /// <summary>
    /// Opens a form in the shared Rapid utility window shell.
    /// </summary>
    private async Task<ContentDialogResult> ShowInWindowAsync(
        IWindowForm form, string title, int width = 0, int height = 0)
    {
        var window = new UtilityWindow((Microsoft.UI.Xaml.FrameworkElement)form, form, title, width, height);
        return await window.ShowAsync();
    }
}
