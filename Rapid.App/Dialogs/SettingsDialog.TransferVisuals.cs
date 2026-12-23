using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;
using static Rapid.App.Dialogs.FormKit;
namespace Rapid.App.Dialogs;
public sealed partial class SettingsDialog
{
    private readonly Slider _selectionStrength = new() { Minimum = 0, Maximum = 80, StepFrequency = 1, Width = 150 };
    private IEnumerable<UIElement> BuildTransferVisuals()
    {
        FrameworkElement Color(string label, string value, Action<string> save) {
            var input = new TextBox { Text = value, Width = 135, MaxLength = 7, PlaceholderText = "#RRGGBB" };
            _featureSavers.Add(() => save(TransferVisuals.Color(input.Text.Trim(), value))); return ColorEditor(input, label);
        }
        NumberBox Number(double value, double min, double max, Action<double> save) {
            var box = new NumberBox { Value = value, Minimum = min, Maximum = max, Width = 135 };
            _featureSavers.Add(() => save(double.IsFinite(box.Value) ? Math.Clamp(box.Value, min, max) : value)); return box;
        }
        _selectionStrength.Value = SelectionHighlight.ClampOpacity(_settings.SelectionOpacity) * 100;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_selectionStrength, "Highlight opacity, percent");
        var strengthLabel = new TextBlock { Width = 36, VerticalAlignment = VerticalAlignment.Center, Text = $"{_selectionStrength.Value:0}%" };
        _selectionStrength.ValueChanged += (_, _) => strengthLabel.Text = $"{_selectionStrength.Value:0}%";
        var strengthEditor = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _selectionStrength, strengthLabel } };
        _featureSavers.Add(() => _settings.SelectionOpacity = SelectionHighlight.ClampOpacity(_selectionStrength.Value / 100));
        var ramp = Toggle(_settings.ProgressColorRamp); var smooth = Toggle(_settings.SmoothHistory);
        var radius = new NumberBox { Minimum = 0, Maximum = 20, Value = _settings.ControlRadius, Width = 135 };
        _featureSavers.Add(() => { _settings.ProgressColorRamp = ramp.IsOn; _settings.SmoothHistory = smooth.IsOn; _settings.ControlRadius = double.IsFinite(radius.Value) ? Math.Clamp(radius.Value, 0, 20) : 4; });
        var dragMode = new ComboBox { ItemsSource = new[] { "Always copy", "Always move", "Move; Ctrl-drag copies" }, SelectedIndex = _settings.FileDragMode switch { "Copy" => 0, "Move" => 1, _ => 2 } };
        _featureSavers.Add(() => _settings.FileDragMode = dragMode.SelectedIndex switch { 0 => "Copy", 1 => "Move", _ => "MoveCtrlCopy" });
        yield return GroupTitle("File drag-out");
        yield return Card(Row("Drag completed files", "Move is the default; hold Ctrl to request copy. Destinations may reject an unsupported operation. External moves do not update rapid's saved path.", dragMode));
        yield return GroupTitle("Selection, progress and history");
        yield return Hint("Choose colors with the native Windows picker or type #RRGGBB. Invalid entries retain the previous color. Save applies table colors/radius; reopen Details to use new graph colors. System high contrast takes precedence over custom table colors.");
        yield return Card(Row("Selection highlight", "Yellow by default; independent of the app accent.", Color("Selection highlight", _settings.SelectionColor, value => _settings.SelectionColor = value)),
            Row("Highlight opacity", "14 percent by default. Slide from 0–80 percent; high contrast uses a full-strength Windows selection color.", strengthEditor),
            Row("Progress color ramp", "Interpolate the active row fill color from 0% to 100%. Completed rows still hide their fill.", ramp),
            Row("Progress at 0%", null, Color("Progress at 0%", _settings.ProgressStartColor, value => _settings.ProgressStartColor = value)),
            Row("Progress at 100%", "Also used as the solid fill color when the ramp is off.", Color("Progress at 100%", _settings.ProgressEndColor, value => _settings.ProgressEndColor = value)),
            Row("Table corner radius", "4 DIP by default; 0 makes only table rows/progress square. Controls normally use 4 DIP; column hovers and confirmation buttons use 6 DIP. Menus/flyouts/dialogs use 8 DIP.", radius));
        yield return Card(Row("Line thickness", "1–5 DIP.", Number(_settings.HistoryLineThickness, 1, 5, value => _settings.HistoryLineThickness = value)),
            Row("Latest-point diameter", "6–16 DIP; smaller markers indicate earlier measured samples.", Number(_settings.HistoryDotSize, 6, 16, value => _settings.HistoryDotSize = value)),
            Row("Rounded history curves", "Visual interpolation only. Actual sample values and CSV are unchanged; missing samples remain gaps.", smooth),
            Row("Download / progress line", null, Color("Download / progress line", _settings.GraphDownloadColor, value => _settings.GraphDownloadColor = value)),
            Row("Upload line", null, Color("Upload line", _settings.GraphUploadColor, value => _settings.GraphUploadColor = value)),
            Row("Logical write line", null, Color("Logical write line", _settings.GraphWriteColor, value => _settings.GraphWriteColor = value)));
    }
}
