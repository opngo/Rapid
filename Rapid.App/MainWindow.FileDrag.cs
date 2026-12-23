using System.Runtime.InteropServices.WindowsRuntime;
using Rapid.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Microsoft.UI.Xaml;
using Microsoft.UI.Input;
using Windows.System;
using Windows.UI.Core;

namespace Rapid.App;
public sealed partial class MainWindow
{
    private const string FileDragMarker = "Rapid.Internal.CompletedFileDrag";
    private SoftwareBitmap? _fileDragBlank;

    // Use the row's ordinary UIElement drag, not ListView's selected-container drag.
    // The latter lifts/animates the whole selection even with a custom drag bitmap.
    private void CompletedRow_DragStarting(UIElement sender, DragStartingEventArgs e)
    {
        if (_rightGestureActive || sender is not FrameworkElement { DataContext: DownloadItem source }) { e.Cancel = true; return; }
        if (!DownloadList.SelectedItems.Contains(source)) {
            DownloadList.SelectedItems.Clear(); DownloadList.SelectedItem = source;
        }
        string[] paths;
        try { paths = FileDragPolicy.GetPaths(DownloadList.SelectedItems.OfType<DownloadItem>()); }
        catch (InvalidOperationException) { e.Cancel = true; return; }
        if (paths.Length == 0) { e.Cancel = true; return; }
        try {
            // Explicitly transparent pixels, set synchronously before drag presentation.
            // Only Windows' small Move/Copy operation badge follows the pointer; no row,
            // filename, selection stack or custom logo snapshot travels with it.
            if (_fileDragBlank is null) {
                _fileDragBlank = new SoftwareBitmap(BitmapPixelFormat.Bgra8, 1, 1, BitmapAlphaMode.Premultiplied);
                _fileDragBlank.CopyFromBuffer(new byte[4].AsBuffer());
            }
            e.DragUI.SetContentFromSoftwareBitmap(_fileDragBlank, new Windows.Foundation.Point(0, 0));
        } catch (Exception ex) when (ex is ArgumentException or System.Runtime.InteropServices.COMException) {
            e.Cancel = true; App.Log("Could not suppress row drag visual: " + ex.GetType().Name); return;
        }
        e.AllowedOperations = FileDragPolicy.NormalizeMode(_settings.FileDragMode) switch {
            "Copy" => DataPackageOperation.Copy, "Move" => DataPackageOperation.Move,
            _ => DataPackageOperation.Copy | DataPackageOperation.Move
        };
        e.Data.Properties[FileDragMarker] = true;
        var copy = FileDragPolicy.ShouldCopy(_settings.FileDragMode, InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down));
        e.Data.RequestedOperation = copy ? DataPackageOperation.Copy : DataPackageOperation.Move;
        e.Data.Properties.Title = copy ? "Copy" : "Move";
        e.Data.SetDataProvider(StandardDataFormats.StorageItems, async request => {
            var deferral = request.GetDeferral();
            try {
                var storage = new List<IStorageItem>();
                foreach (var path in paths) {
                    if (Directory.Exists(path)) storage.Add(await StorageFolder.GetFolderFromPathAsync(path));
                    else storage.Add(await StorageFile.GetFileFromPathAsync(path));
                }
                request.SetData(storage.AsReadOnly());
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException) {
                App.Log("File drag could not provide storage items: " + ex.GetType().Name);
            } finally { deferral.Complete(); }
        });
        // The drop target performs copy/move. Never move a ListView container or delete
        // a source file in a DragCompleted callback.
    }
}
