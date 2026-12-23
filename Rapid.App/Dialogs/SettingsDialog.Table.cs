using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rapid.Core;
using static Rapid.App.Dialogs.FormKit;

namespace Rapid.App.Dialogs;

public sealed partial class SettingsDialog
{
    private readonly TextBox _accentHex = new() { Width = 150, PlaceholderText = "System or #RRGGBB" };
    private readonly TextBox _textHex = new() { Width = 150, PlaceholderText = "System or #RRGGBB" };
    private readonly Slider _rowFont = new() { Width = 160, Minimum = 11, Maximum = 18, StepFrequency = 1 };
    private readonly Slider _stripes = new() { Width = 160, Minimum = 0, Maximum = 15, StepFrequency = 1 };
    private readonly ToggleSwitch _fileIcons = new();
    private readonly ComboBox _dateFormat = new() { ItemsSource = new[] { "Date and time", "Date only", "ISO date" } };
    private readonly StackPanel _columnEditor = new() { Spacing = 6 };
    private List<DownloadColumn> _columnDraft = [];

    private IEnumerable<UIElement> BuildTableCustomization()
    {
        _accentHex.Text = _settings.AccentColor; _textHex.Text = _settings.RowTextColor;
        _rowFont.Value = _settings.RowFontSize; _stripes.Value = _settings.StripeOpacity * 100;
        _fileIcons.IsOn = _settings.ShowFileIcons;
        _dateFormat.SelectedIndex = _settings.DateDisplayFormat switch { "d" => 1, "yyyy-MM-dd" => 2, _ => 0 };
        _columnDraft = TableAppearance.Normalize(_settings.Columns); RenderColumnEditor();
        yield return GroupTitle("Table and colors");
        yield return Card(Row("App accent color", "System or #RRGGBB. Row progress and selection now have independent options below. High contrast uses Windows colors.", ColorEditor(_accentHex, "App accent color", allowSystem: true)),
            Row("Row text color", "Use System for automatic light/dark contrast.", ColorEditor(_textHex, "Row text color", allowSystem: true)),
            Row("Text size", "11–18 px; compressed rows keep a fixed 30 px height.", _rowFont),
            Row("Alternating background shades", "Neutral light/dark shading, never the accent color. 2 percent by default. 0 disables striping; maximum 15 percent.", _stripes),
            Row("File-type icons", null, _fileIcons), Row("Added date format", null, _dateFormat));
        yield return GroupTitle("Columns");
        yield return Hint("Show/hide, reorder and set widths in pixels. Name is required and stretches to use remaining space. More visible columns may need a wider window. Progress stays in the row fill, not a column.");
        yield return _columnEditor;
        var minimal = new Button { Content = "Minimal columns" };
        var detailed = new Button { Content = "Detailed columns" };
        minimal.Click += (_, _) => { _columnDraft = TableAppearance.Defaults(); foreach (var c in _columnDraft) c.Visible = c.Key is "Name" or "Speed" or "Date"; RenderColumnEditor(); };
        detailed.Click += (_, _) => { _columnDraft = TableAppearance.Defaults(); foreach (var c in _columnDraft) c.Visible = c.Key is "Name" or "Size" or "Speed" or "Date" or "Status" or "ETA"; RenderColumnEditor(); };
        yield return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { minimal, detailed } };
    }
    private void RenderColumnEditor()
    {
        _columnEditor.Children.Clear();
        for (var i = 0; i < _columnDraft.Count; i++) {
            var index = i; var column = _columnDraft[i];
            var columnLabel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { SettingsIcons.Create("column:" + column.Key), new TextBlock { Text = column.Key, VerticalAlignment = VerticalAlignment.Center } } };
            var visible = new CheckBox { Content = columnLabel, IsChecked = column.Visible, IsEnabled = column.Key != "Name", Width = 135 };
            AutomationProperties.SetName(visible, "Show " + column.Key + " column");
            visible.Checked += (_, _) => column.Visible = true; visible.Unchecked += (_, _) => column.Visible = false;
            var width = new NumberBox { Value = column.Width, Minimum = 65, Maximum = 400, Width = 100, SmallChange = 5 };
            AutomationProperties.SetName(width, column.Key + " width");
            width.ValueChanged += (_, _) => column.Width = double.IsFinite(width.Value) ? Math.Clamp(width.Value, 65, 400) : 110;
            var up = new Button { Content = new FontIcon { Glyph = "\uE70E", FontSize = 12 }, IsEnabled = i > 0 };
            var down = new Button { Content = new FontIcon { Glyph = "\uE70D", FontSize = 12 }, IsEnabled = i < _columnDraft.Count - 1 };
            AutomationProperties.SetName(up, "Move " + column.Key + " up"); AutomationProperties.SetName(down, "Move " + column.Key + " down");
            up.Click += (_, _) => { (_columnDraft[index - 1], _columnDraft[index]) = (_columnDraft[index], _columnDraft[index - 1]); RenderColumnEditor(); };
            down.Click += (_, _) => { (_columnDraft[index + 1], _columnDraft[index]) = (_columnDraft[index], _columnDraft[index + 1]); RenderColumnEditor(); };
            _columnEditor.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { visible, width, up, down } });
        }
    }
    private void SaveTableCustomization()
    {
        _settings.AccentColor = TransferVisuals.SettingsColor(_accentHex.Text, _settings.AccentColor, true);
        _settings.RowTextColor = TransferVisuals.SettingsColor(_textHex.Text, _settings.RowTextColor, true);
        _settings.RowFontSize = _rowFont.Value; _settings.StripeOpacity = _stripes.Value / 100;
        _settings.ShowFileIcons = _fileIcons.IsOn;
        _settings.DateDisplayFormat = _dateFormat.SelectedIndex switch { 1 => "d", 2 => "yyyy-MM-dd", _ => "g" };
        _settings.Columns = TableAppearance.Normalize(_columnDraft);
    }
    private void ResetTableCustomization()
    {
        _accentHex.Text = _textHex.Text = "System"; _rowFont.Value = 14; _stripes.Value = TableStripes.DefaultOpacity * 100; _fileIcons.IsOn = true; _dateFormat.SelectedIndex = 0;
        _columnDraft = TableAppearance.Defaults(); RenderColumnEditor();
    }
}
