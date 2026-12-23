using Rapid.Core;

namespace Rapid.App.Dialogs;

public sealed partial class NewDownloadDialog
{
    private CancellationTokenSource? _metadataCancellation;
    private async Task ProbeMetadataAsync()
    {
        _metadataCancellation?.Cancel();
        if (Address == _browserCaptureAddress) return;
        var cancellation = _metadataCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var address = Address;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return;
        try {
            await Task.Delay(450, cancellation.Token);
            using var client = new HttpClient();
            using var request = new HttpRequestMessage(HttpMethod.Head, uri);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation.Token);
            response.EnsureSuccessStatusCode();
            if (Address != address || cancellation.IsCancellationRequested) return;
            _captureAddress = address;
            _captureSize = response.Content.Headers.ContentLength;
            _captureMime = response.Content.Headers.ContentType?.MediaType;
            var name = response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                ?? Uri.UnescapeDataString(Path.GetFileName(uri.AbsolutePath));
            if (string.IsNullOrWhiteSpace(FileNameBox.Text) && !string.IsNullOrWhiteSpace(name))
                FileNameBox.Text = Path.GetFileName(name);
            UpdateButtons(); UpdateHint();
        } catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or ArgumentException or IOException) {
            if (Address == address && !cancellation.IsCancellationRequested)
                SourceSummary.Text = "Size unavailable — the server did not provide file metadata. You can still download.";
        } finally { cancellation.Dispose(); if (ReferenceEquals(_metadataCancellation, cancellation)) _metadataCancellation = null; }
    }
}
