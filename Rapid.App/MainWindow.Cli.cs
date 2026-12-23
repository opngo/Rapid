using Rapid.Core;

namespace Rapid.App;

public sealed partial class MainWindow
{
    private bool _readingCliSessions;
    private long _lastCliRead;
    private bool _cliWindowClosed;
    private string _cliSnapshotStamp = "";
    private async Task RefreshCliSessionsAsync()
    {
        if (_cliWindowClosed || _readingCliSessions || Environment.TickCount64 - _lastCliRead < 2000) return;
        _readingCliSessions = true; _lastCliRead = Environment.TickCount64;
        try {
            var sessions = await Task.Run(CliSessionSnapshot.ReadAll);
            if (_cliWindowClosed) return;
            var stamp = string.Join("|", sessions.Select(s => $"{s.Id}:{s.Updated.UtcTicks}:{s.Finished}:{s.Jobs.Any(j => j.Status is DownloadStatus.Downloading or DownloadStatus.Queued)}"));
            if (stamp == _cliSnapshotStamp) return;
            _cliSnapshotStamp = stamp;
            _downloads.SyncCliSessions(sessions);
            _listDirty = true;
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            App.Log("CLI sessions could not be read: " + ex.Message);
        } finally { _readingCliSessions = false; }
    }
}
