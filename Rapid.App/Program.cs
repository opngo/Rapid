using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using System.Security.Principal;

namespace Rapid.App;

internal static class Program
{
    private const string InstanceKey = "MarekCodex.Rapid.Singleton.v1";

    [STAThread]
    private static int Main()
    {
        try {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            // Same-user/session event avoids blocking an STA on activation redirection.
            var user = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
            using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Rapid.Show." + user);
            var primary = AppInstance.FindOrRegisterForKey(InstanceKey);
            if (!primary.IsCurrent) {
                var files = Services.FileOpenRelay.Supported(Environment.GetCommandLineArgs().Skip(1));
                if (files.Length > 0) Services.FileOpenRelay.Send(files);
                show.Set(); return 0;
            }
            RegisteredWaitHandle? listener = null;
            using var relayCancellation = new CancellationTokenSource();
            try {
                Application.Start(initialization => {
                    DispatcherQueueSynchronizationContext context = new(DispatcherQueue.GetForCurrentThread());
                    SynchronizationContext.SetSynchronizationContext(context);
                    var app = new App();
                    _ = Services.FileOpenRelay.ListenAsync(app.RequestOpenFiles, relayCancellation.Token);
                    listener = ThreadPool.RegisterWaitForSingleObject(show, (_, _) => app.RequestShowWindow(), null, Timeout.Infinite, false);
                    GC.KeepAlive(app);
                });
            } finally { relayCancellation.Cancel(); listener?.Unregister(null); }
            return Environment.ExitCode;
        } catch (Exception ex) {
            App.Log("Fatal entry-point exception: " + ex);
            App.ShowStartupFailure(ex);
            return 1;
        }
    }
}
