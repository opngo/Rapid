using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Rapid.Core;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace Rapid.App;

public sealed partial class MainWindow
{
    private readonly DispatcherTimer _searchRefresh = new() { Interval = TimeSpan.FromMilliseconds(140) };
    private bool _outsideCommandPressed;
    private bool _showHidden;
    private bool _rightGestureActive, _rightDragging, _dragAdditive;
    private long _suppressRightMenuUntil;
    private uint _dragPointerId;
    private Point _dragStart, _dragPosition;
    private double _dragStartScroll;
    private DownloadItem? _pressedItem;
    private ScrollViewer? _dragScroll;
    private DispatcherTimer? _dragTimer;
    private readonly HashSet<DownloadItem> _dragOriginal = [];
    private readonly Dictionary<DownloadItem, SelectionBox> _dragRows = [];

    private void InitializeDragSelection()
    {
        _searchRefresh.Tick += (_, _) => { _searchRefresh.Stop(); if (_uiReady) Refresh(); };
        RootGrid.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OutsideTable_Pressed), true);
        RootGrid.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OutsideTable_Released), true);
        // handledEventsToo allows a gesture to begin on native ListViewItem content.
        DownloadList.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(Selection_Pressed), true);
        DownloadList.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(Selection_Moved), true);
        DownloadList.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(Selection_Released), true);
        DownloadList.PointerCaptureLost += Selection_CaptureLost;
        DownloadList.PointerCanceled += Selection_CaptureLost;
        RootGrid.PreviewKeyDown += (_, e) => {
            if (_rightGestureActive && e.Key == VirtualKey.Escape) { e.Handled = true; CancelDragSelection(); }
        };
        Closed += (_, _) => { _searchRefresh.Stop(); _dragTimer?.Stop(); _rightGestureActive = false; };
    }
    private void ClearTableSelection()
    {
        if (_rightGestureActive || DownloadList.SelectedItems.Count == 0) return;
        DownloadList.SelectedItems.Clear();
        _contextItem = null;
    }
    private void OutsideTable_Pressed(object sender, PointerRoutedEventArgs e)
    {
        _outsideCommandPressed = false;
        var source = e.OriginalSource as DependencyObject;
        if (FindAncestor<ListView>(source) == DownloadList || ReferenceEquals(source, DownloadList)) return;
        // Keep row commands usable: clear only after their routed Click has run.
        _outsideCommandPressed = FindAncestor<CommandBar>(source) is not null;
        if (_outsideCommandPressed) return;
        ClearTableSelection();
    }
    private void OutsideTable_Released(object sender, PointerRoutedEventArgs e)
    {
        if (!_outsideCommandPressed) return;
        _outsideCommandPressed = false;
        // Let the native button's release/click handlers capture selection before clearing it.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, ClearTableSelection);
    }
    private static T? Descendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) return found;
            if (Descendant<T>(child) is { } nested) return nested;
        }
        return null;
    }
    private void Selection_Pressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(DownloadList);
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse || !point.Properties.IsRightButtonPressed || _rightGestureActive) return;
        // Preserve normal scrollbar gestures and left-button selection.
        if (FindAncestor<ScrollBar>(e.OriginalSource as DependencyObject) is not null) return;
        _pressedItem = FindAncestor<ListViewItem>(e.OriginalSource as DependencyObject)?.Content as DownloadItem;
        _dragOriginal.Clear(); foreach (var item in Selection()) _dragOriginal.Add(item);
        _dragRows.Clear(); _dragStart = _dragPosition = point.Position;
        _dragScroll = Descendant<ScrollViewer>(DownloadList); _dragStartScroll = _dragScroll?.VerticalOffset ?? 0;
        _dragAdditive = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
        _dragPointerId = e.Pointer.PointerId; _rightDragging = false;
        _rightGestureActive = DownloadList.CapturePointer(e.Pointer);
        if (_rightGestureActive) { RowMenu.Hide(); e.Handled = true; }
    }
    private void Selection_Moved(object sender, PointerRoutedEventArgs e)
    {
        if (!_rightGestureActive || e.Pointer.PointerId != _dragPointerId) return;
        var point = e.GetCurrentPoint(DownloadList);
        if (!point.Properties.IsRightButtonPressed) { CancelDragSelection(); return; }
        _dragPosition = point.Position;
        if (!_rightDragging && Math.Abs(_dragPosition.X - _dragStart.X) + Math.Abs(_dragPosition.Y - _dragStart.Y) < 6) return;
        e.Handled = true;
        if (!_rightDragging) {
            _rightDragging = true; _contextItem = null;
            _dragTimer ??= MakeDragTimer(); _dragTimer.Start();
        }
        UpdateDragSelection();
    }
    private DispatcherTimer MakeDragTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        timer.Tick += (_, _) => {
            if (!_rightGestureActive || !_rightDragging) return;
            if (_dragScroll is { } scroll) {
                var delta = _dragPosition.Y < 28 ? -18 : _dragPosition.Y > DownloadList.ActualHeight - 28 ? 18 : 0;
                if (delta != 0) scroll.ChangeView(null, Math.Clamp(scroll.VerticalOffset + delta, 0, scroll.ScrollableHeight), null, true);
            }
            UpdateDragSelection();
        };
        return timer;
    }
    private void UpdateDragSelection()
    {
        var offset = _dragScroll?.VerticalOffset ?? 0;
        var box = SelectionBox.Between(_dragStart.X, _dragStart.Y + _dragStartScroll, _dragPosition.X, _dragPosition.Y + offset);
        // Cache encountered row rectangles in content coordinates. Earlier rows remain
        // selectable after virtualization removes their containers during auto-scroll.
        foreach (var item in _visible) {
            if (DownloadList.ContainerFromItem(item) is not FrameworkElement row || !row.IsLoaded || row.ActualHeight <= 0) continue;
            var bounds = row.TransformToVisual(DownloadList).TransformBounds(new Rect(0, 0, row.ActualWidth, row.ActualHeight));
            _dragRows[item] = new SelectionBox(bounds.X, bounds.Y + offset, bounds.Width, bounds.Height);
        }
        var wanted = _dragRows.Where(p => box.Intersects(p.Value)).Select(p => p.Key).ToHashSet();
        if (_dragAdditive) wanted.UnionWith(_dragOriginal);
        var before = Selection().ToHashSet();
        if (!before.SetEquals(wanted)) {
            _syncing = true;
            try {
                foreach (var item in before) if (!wanted.Contains(item)) DownloadList.SelectedItems.Remove(item);
                foreach (var item in wanted) if (!before.Contains(item)) DownloadList.SelectedItems.Add(item);
            } finally { _syncing = false; }
            UpdateToolbar(); UpdateDetails();
        }
        var left = Math.Clamp(box.X, 0, DownloadList.ActualWidth);
        var top = Math.Clamp(box.Y - offset, 0, DownloadList.ActualHeight);
        var right = Math.Clamp(box.X + box.Width, 0, DownloadList.ActualWidth);
        var bottom = Math.Clamp(box.Y + box.Height - offset, 0, DownloadList.ActualHeight);
        Canvas.SetLeft(SelectionMarquee, left); Canvas.SetTop(SelectionMarquee, top);
        SelectionMarquee.Width = Math.Max(0, right - left); SelectionMarquee.Height = Math.Max(0, bottom - top);
        SelectionMarquee.Visibility = Visibility.Visible;
    }
    private void Selection_Released(object sender, PointerRoutedEventArgs e)
    {
        if (!_rightGestureActive || e.Pointer.PointerId != _dragPointerId) return;
        e.Handled = true; _dragPosition = e.GetCurrentPoint(DownloadList).Position;
        if (_rightDragging) UpdateDragSelection();
        else if (_pressedItem is { } item && !DownloadList.SelectedItems.Contains(item)) {
            if (!_dragAdditive) DownloadList.SelectedItems.Clear();
            DownloadList.SelectedItems.Add(item);
        }
        _rightGestureActive = false; _suppressRightMenuUntil = Environment.TickCount64 + 400;
        _dragTimer?.Stop(); SelectionMarquee.Visibility = Visibility.Collapsed;
        DownloadList.ReleasePointerCapture(e.Pointer);
        _contextItem = Selection().FirstOrDefault();
        // Keep refresh deferred until the menu has captured the selected items.
        RowMenu.ShowAt(DownloadList, new FlyoutShowOptions { Position = new Point(
            Math.Clamp(_dragPosition.X, 0, DownloadList.ActualWidth), Math.Clamp(_dragPosition.Y, 0, DownloadList.ActualHeight)),
            ShowMode = FlyoutShowMode.Standard });
        _dragRows.Clear(); _dragOriginal.Clear(); _pressedItem = null;
    }
    private void Selection_CaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (_rightGestureActive && e.Pointer.PointerId == _dragPointerId) CancelDragSelection();
    }
    private void CancelDragSelection()
    {
        _rightGestureActive = false; _suppressRightMenuUntil = Environment.TickCount64 + 400;
        _dragTimer?.Stop(); SelectionMarquee.Visibility = Visibility.Collapsed;
        DownloadList.ReleasePointerCaptures();
        DownloadList.SelectedItems.Clear();
        foreach (var item in _dragOriginal) if (_visible.Contains(item)) DownloadList.SelectedItems.Add(item);
        _dragRows.Clear(); _dragOriginal.Clear(); _pressedItem = null;
    }
    private void HideSelected_Click(object sender, RoutedEventArgs e)
    {
        var items = Selection().Where(i => !i.IsHidden).ToList();
        foreach (var item in items) item.IsHidden = true;
        _downloads.Save(); Refresh();
        ShowNotice("Downloads hidden", "Files are untouched and active transfers continue. Use the list context menu → Show hidden downloads to recover them.", "Undo", () => {
            foreach (var item in items) item.IsHidden = false;
            _downloads.Save(); Refresh();
        });
    }
    private void UnhideSelected_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in Selection()) item.IsHidden = false;
        _downloads.Save(); Refresh();
    }
    private void UpdateHiddenMenuLabel()
    {
        ShowHiddenToggle.Text = _showHidden ? "Hide hidden downloads" : "Show hidden downloads";
    }
    private void ShowHiddenToggle_Click(object sender, RoutedEventArgs e)
    {
        _showHidden = !_showHidden; UpdateHiddenMenuLabel(); Refresh();
    }
    private void ShowHidden_Click(object sender, RoutedEventArgs e)
    {
        _showHidden = true; UpdateHiddenMenuLabel(); Refresh();
    }
}
