using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;

namespace Rapid.App;

/// <summary>Edge-to-edge HTTP percentage or real verified torrent pieces.</summary>
[TemplatePart(Name = "PART_Fill", Type = typeof(Border))]
public sealed class RowProgressFill : Control
{
    public static AppSettings Appearance { get; set; } = new();
    private Border? _fill;
    private Canvas? _scatter;
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(RowProgressFill), new PropertyMetadata(0d, Changed));
    public static readonly DependencyProperty SnapshotProperty = DependencyProperty.Register(
        nameof(Snapshot), typeof(TorrentSnapshot), typeof(RowProgressFill), new PropertyMetadata(null, Changed));
    public static readonly DependencyProperty CompleteProperty = DependencyProperty.Register(
        nameof(Complete), typeof(bool), typeof(RowProgressFill), new PropertyMetadata(false, Changed));
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public TorrentSnapshot? Snapshot { get => (TorrentSnapshot?)GetValue(SnapshotProperty); set => SetValue(SnapshotProperty, value); }
    public bool Complete { get => (bool)GetValue(CompleteProperty); set => SetValue(CompleteProperty, value); }
    public RowProgressFill()
    {
        DefaultStyleKey = typeof(RowProgressFill); IsHitTestVisible = false; IsTabStop = false;
        SizeChanged += (_, _) => Update(); Loaded += (_, _) => Update(); ActualThemeChanged += (_, _) => Update();
    }
    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate(); _fill = GetTemplateChild("PART_Fill") as Border;
        _scatter = GetTemplateChild("PART_Scatter") as Canvas; Update();
    }
    private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((RowProgressFill)sender).Update();
    private void Update()
    {
        if (_fill is null || _scatter is null) return;
        var hidden = Complete || Value >= 100 || Rapid.App.Services.AccessibilityState.IsHighContrast;
        _fill.Visibility = !hidden && Snapshot is null ? Visibility.Visible : Visibility.Collapsed;
        var color = Appearance.ProgressColorRamp ? TransferVisuals.ProgressColor(Value, Appearance.ProgressStartColor, Appearance.ProgressEndColor) : Appearance.ProgressEndColor;
        var brush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Rapid.App.Services.AppearanceColors.Parse(color, Microsoft.UI.Colors.Green));
        _fill.Background = brush; _fill.CornerRadius = new CornerRadius(Appearance.ControlRadius);
        _fill.Width = ActualWidth * Math.Clamp(double.IsFinite(Value) ? Value : 0, 0, 100) / 100;
        _scatter.Children.Clear();
        if (hidden || Snapshot?.VerifiedPieces is not { Length: > 0 } pieces || ActualWidth <= 0) return;
        // Aggregate all pieces into at most one bin per logical pixel. Opacity is the
        // fraction verified within that bin; positions never come from total progress.
        var bins = PieceMapBins.Aggregate(pieces, Math.Min(600, Math.Max(1, (int)ActualWidth)));
        for (var i = 0; i < bins.Length; i++) {
            if (bins[i] <= 0) continue;
            var block = new Border { Width = ActualWidth / bins.Length + .2, Height = ActualHeight,
                Background = brush, Opacity = bins[i], CornerRadius = new CornerRadius(Appearance.ControlRadius) };
            Canvas.SetLeft(block, i * ActualWidth / bins.Length); _scatter.Children.Add(block);
        }
    }
}
