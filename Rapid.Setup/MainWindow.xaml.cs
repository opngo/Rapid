using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;

namespace Rapid.Setup;
public partial class MainWindow : Window
{
    private bool ready, busy, complete, removed;
    public MainWindow(bool uninstall, bool deleteData)
    {
        InitializeComponent();
        var workArea = SystemParameters.WorkArea;
        var maxHeight = Math.Max(320, workArea.Height); var maxWidth = Math.Max(320, workArea.Width);
        MinHeight = Math.Min(MinHeight, maxHeight); MinWidth = Math.Min(MinWidth, maxWidth);
        MaxHeight = maxHeight; MaxWidth = maxWidth; Height = Math.Min(Height, maxHeight); Width = Math.Min(Width, maxWidth);
        Footer.Text = $"Rapid {SetupEngine.Version} · Windows x64";
        LocationText.Text = SetupEngine.InstallDirectory;
        RepairOption.IsEnabled = RemoveOption.IsEnabled = SetupEngine.Installed;
        ready = true;
        if (uninstall && SetupEngine.Installed) RemoveOption.IsChecked = true;
        DeleteData.IsChecked = deleteData; RefreshAction();
        SourceInitialized += (_, _) => {
            try { var handle = new WindowInteropHelper(this).Handle; var value = 1; DwmSetWindowAttribute(handle, 20, ref value, sizeof(int)); value = 2; DwmSetWindowAttribute(handle, 33, ref value, sizeof(int)); }
            catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        };
        Closed += (_, _) => Application.Current.Shutdown(complete || Activity.Visibility != Visibility.Visible ? 0 : 1);
        Loaded += (_, _) => {
            if (SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast)
                BeginAnimation(OpacityProperty, new DoubleAnimation(.4, 1, TimeSpan.FromMilliseconds(220)));
            Primary.Focus();
        };
    }
    private SetupAction Selected => RemoveOption.IsChecked == true ? SetupAction.Uninstall : RepairOption.IsChecked == true ? SetupAction.Repair : SetupAction.Install;
    private void ActionChanged(object sender, RoutedEventArgs e) { if (ready) RefreshAction(); }
    private void RefreshAction()
    {
        Associations.Visibility = Selected == SetupAction.Uninstall ? Visibility.Collapsed : Visibility.Visible;
        DeleteData.Visibility = Selected == SetupAction.Uninstall ? Visibility.Visible : Visibility.Collapsed;
        Heading.Text = Selected switch { SetupAction.Uninstall => "Uninstall Rapid", SetupAction.Repair => "Repair Rapid", _ => SetupEngine.Installed ? "Update Rapid" : "Install Rapid" };
        Description.Text = Selected switch {
            SetupAction.Uninstall => "Remove Rapid from this Windows account.",
            SetupAction.Repair => "Restore installed program files without changing your settings.",
            _ => "Install for your Windows account. No administrator access required."
        };
        Primary.Content = Selected switch { SetupAction.Uninstall => "Uninstall", SetupAction.Repair => "Repair", _ => SetupEngine.Installed ? "Update" : "Install" };
        ActionHint.Text = Selected switch {
            SetupAction.Uninstall => "The entire program folder is removed, including files placed inside it. Other download destinations and settings are kept by default.",
            SetupAction.Repair => "Restore this version’s bundled program files. Your settings, history and download destinations stay in place.",
            _ => "Close Rapid before continuing. Startup remains off unless enabled in the app."
        };
    }
    private async void PrimaryClick(object sender, RoutedEventArgs e)
    {
        if (complete) {
            if (!removed) { try { Process.Start(new ProcessStartInfo(Path.Combine(SetupEngine.InstallDirectory, "Rapid.App.exe")) { UseShellExecute = true, WorkingDirectory = SetupEngine.InstallDirectory }); } catch (Exception ex) { Status.Text = "Could not launch rapid: " + ex.Message; return; } }
            Application.Current.Shutdown(0); return;
        }
        if (busy) return;
        var action = Selected; var delete = action == SetupAction.Uninstall && DeleteData.IsChecked == true;
        if (delete && MessageBox.Show(this, "Permanently delete the entire folder below, including any downloaded files saved inside it? Other download destinations are untouched.\n\n" + SetupEngine.DataDirectory, "Delete rapid app data?", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        busy = true; Associations.IsEnabled = false; CloseButton.IsEnabled = false; Actions.IsEnabled = DeleteData.IsEnabled = Primary.IsEnabled = false;
        Activity.Visibility = Visibility.Visible;
        Progress.Visibility = Visibility.Visible;
        Progress.IsIndeterminate = SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
        Progress.Value = 0;
        Status.Text = action == SetupAction.Uninstall ? "Uninstalling Rapid…" : action == SetupAction.Repair ? "Repairing Rapid…" : "Installing Rapid…";
        Footer.Text = "Keep setup open until the operation finishes.";
        try {
            await SetupEngine.RunAsync(action, delete, text => Status.Text = text, TorrentAssociation.IsChecked == true, MagnetAssociation.IsChecked == true, MagnetProtocolAssociation.IsChecked == true);
            Progress.IsIndeterminate = false; Progress.Value = 100;
            complete = true; removed = action == SetupAction.Uninstall;
            Heading.Text = removed ? "Rapid uninstalled" : "Installation complete";
            Description.Text = removed ? "rapid’s program files have been removed." : "rapid is installed and ready when you are.";
            Status.Text = removed ? delete ? "Program files and the selected app-data folder were removed." : "Settings and download destinations were kept." : "Setup completed. No startup preference was changed.";
            Actions.Visibility = DeleteData.Visibility = Associations.Visibility = Visibility.Collapsed;
            Primary.Content = removed ? "Close" : "Open Rapid";
            Footer.Text = removed ? "Uninstall complete." : "Rapid is available from the Start menu.";
        } catch (Exception ex) {
            Progress.IsIndeterminate = false; Progress.Value = 0;
            Heading.Text = "Setup failed";
            Status.Text = ex.Message; Footer.Text = "Setup did not complete.\nNo success is assumed from an unfinished operation.";
            Actions.IsEnabled = true; DeleteData.IsEnabled = true; Associations.IsEnabled = true;
        } finally { busy = false; CloseButton.IsEnabled = true; Primary.IsEnabled = true; Progress.IsIndeterminate = false; }
    }
    private void CloseClick(object sender, RoutedEventArgs e) { if (!busy) Close(); }
    private void OnClosing(object? sender, CancelEventArgs e) { if (busy) e.Cancel = true; }
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
