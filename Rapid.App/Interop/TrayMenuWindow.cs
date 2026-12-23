using System.Runtime.InteropServices;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Rapid.App.Dialogs;

namespace Rapid.App.Interop;

/// <summary>A dedicated, invisible WinUI owner lets tray flyouts work while the main window is hidden.</summary>
internal sealed class TrayMenuWindow : IDisposable
{
    private readonly Window _owner = new() { Title = "rapid tray menu" };
    private readonly Grid _anchor = new() { Width = 1, Height = 1, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
    private readonly nint _handle;
    private MenuFlyout? _menu;
    private bool _disposed;
    private bool _pending;
    private bool _acrylic;
    public event Action? Failed;
    public TrayMenuWindow()
    {
        try {
        _owner.Content = _anchor;
        _owner.AppWindow.IsShownInSwitchers = false;
        if (_owner.AppWindow.Presenter is OverlappedPresenter presenter) {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
        }
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(_owner);
        // Only the 1px anchor HWND is transparent, not the separate popup HWNDs.
        var style = GetWindowLongPtr(_handle, -20).ToInt64();
        SetWindowLongPtr(_handle, -20, (nint)(style | 0x00080000L | 0x00000080L)); // LAYERED | TOOLWINDOW
        if (!SetLayeredWindowAttributes(_handle, 0, 0, 2)) throw new InvalidOperationException("Could not prepare the tray menu owner.");
        _anchor.Loaded += (_, _) => {
            try { OpenPending(); }
            catch (Exception ex) { App.Log("Deferred WinUI tray menu failed: " + ex); _owner.AppWindow.Hide(); Failed?.Invoke(); }
        };
        _owner.Activated += (_, e) => { if (e.WindowActivationState == WindowActivationState.Deactivated) _menu?.Hide(); };
        } catch { _owner.Close(); throw; }
    }
    public void Show(IReadOnlyList<TrayIcon.MenuEntry> entries, ElementTheme theme)
    {
        if (_disposed) return;
        _menu?.Hide();
        _anchor.RequestedTheme = theme;
        _acrylic = DesktopAcrylicController.IsSupported() && !Rapid.App.Services.AccessibilityState.IsHighContrast;
        _menu = new MenuFlyout();
        if (_acrylic) _menu.SystemBackdrop = new DesktopAcrylicBackdrop();
        // An opaque, theme-readable surface is used when Acrylic is unavailable.
        _menu.MenuFlyoutPresenterStyle = PresenterStyle(theme);
        foreach (var entry in entries) _menu.Items.Add(Build(entry));
        _menu.Closed += (_, _) => {
            _pending = false;
            if (!_disposed) _owner.AppWindow.Hide();
        };
        if (!GetCursorPos(out var point)) throw new InvalidOperationException("Could not locate the tray menu.");
        _owner.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(point.X, point.Y, 1, 1));
        _pending = true;
        SetForegroundWindow(_handle);
        _owner.Activate();
        if (_anchor.XamlRoot is not null) OpenPending();
    }
    private Style PresenterStyle(ElementTheme theme)
    {
        var contrast = Rapid.App.Services.AccessibilityState.IsHighContrast;
        var color = contrast ? new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.Background)
            : theme == ElementTheme.Light ? Microsoft.UI.ColorHelper.FromArgb(255, 243, 243, 243) : Microsoft.UI.ColorHelper.FromArgb(255, 32, 32, 32);
        var style = new Style(typeof(MenuFlyoutPresenter));
        style.Setters.Add(new Setter(FrameworkElement.RequestedThemeProperty, theme));
        style.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(8)));
        style.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(_acrylic ? Microsoft.UI.Colors.Transparent : color)));
        return style;
    }
    private void OpenPending()
    {
        if (!_pending || _disposed || _menu is null || _anchor.XamlRoot is null) return;
        _pending = false;
        _menu.ShowAt(_anchor, new FlyoutShowOptions { Position = new Windows.Foundation.Point(0, 0), Placement = FlyoutPlacementMode.Auto, ShowMode = FlyoutShowMode.Standard });
    }
    private MenuFlyoutItemBase Build(TrayIcon.MenuEntry entry)
    {
        MenuFlyoutItemBase item;
        if (entry.Children is { } children) {
            var sub = new MenuFlyoutSubItem { Text = entry.Text, Icon = Icon(entry.IconKey) };
            foreach (var child in children) sub.Items.Add(Build(child));
            item = sub;
        } else if (entry.Run is null) item = new MenuFlyoutSeparator();
        else if (entry.IsChecked is not null) {
            var choice = new ToggleMenuFlyoutItem { Text = entry.Text, IsChecked = entry.IsChecked() };
            choice.Click += (_, _) => Run(entry.Run); item = choice;
        } else {
            var command = new MenuFlyoutItem { Text = entry.Text, Icon = Icon(entry.IconKey) };
            command.Click += (_, _) => Run(entry.Run); item = command;
        }
        // Submenu presenters are created lazily. Give each its own native backdrop
        // when its items load; no shared controller and no polling/timers.
        item.Loaded += (_, _) => _anchor.DispatcherQueue.TryEnqueue(() => {
            try { ApplyPopupBackdrops(); } catch (Exception ex) { App.Log("Tray Acrylic unavailable: " + ex.Message); }
        });
        return item;
    }
    private static IconElement? Icon(string? key) => key is null ? null : SettingsIcons.Create(key, 16);
    private void ApplyPopupBackdrops()
    {
        if (_disposed || _anchor.XamlRoot is not { } root) return;
        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(root))
            if (popup.Child is DependencyObject child) Visit(child);
        void Visit(DependencyObject node) {
            if (node is MenuFlyoutPresenter presenter) {
                presenter.RequestedTheme = _anchor.RequestedTheme;
                presenter.CornerRadius = new CornerRadius(8);
                if (_acrylic && presenter.SystemBackdrop is null) {
                    presenter.Background = new SolidColorBrush(_anchor.RequestedTheme == ElementTheme.Light ? Microsoft.UI.ColorHelper.FromArgb(255, 243, 243, 243) : Microsoft.UI.ColorHelper.FromArgb(255, 32, 32, 32));
                    presenter.SystemBackdrop = new DesktopAcrylicBackdrop();
                    presenter.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                }
            }
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) Visit(VisualTreeHelper.GetChild(node, i));
        }
    }
    private void Run(Action action)
    {
        _menu?.Hide();
        _anchor.DispatcherQueue.TryEnqueue(() => { try { action(); } catch (Exception ex) { App.Log("Tray action failed: " + ex); } });
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true; _pending = false;
        _menu?.Hide(); if (_menu is not null) _menu.SystemBackdrop = null; _menu = null; _owner.Close();
    }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(nint window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern nint SetWindowLongPtr(nint window, int index, nint value);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint window, uint color, byte alpha, uint flags);
}
