using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Unieditor.Avalonia.Controls;

namespace Unieditor.Avalonia.Views;

public sealed class CoverSelectedEventArgs : EventArgs
{
    public CoverSelectedEventArgs(string preset)
    {
        Preset = preset;
    }

    /// <summary>The chosen cover preset key, for example "ocean".</summary>
    public string Preset { get; }
}

/// <summary>
/// Reusable preset swatch grid for page covers. Each option renders a themed gradient preview
/// and an overlaid check for the current selection; picking an option raises
/// <see cref="CoverSelected"/> and the host owns the flyout lifecycle and document mutation.
/// </summary>
public partial class CoverPickerView : UserControl
{
    private readonly List<CoverOption> _options = [];
    private string? _selectedPreset;

    public CoverPickerView()
    {
        InitializeComponent();
        foreach (var preset in PageHeaderView.CoverPresets)
        {
            var swatch = new Border
            {
                Classes = { "cover-swatch", $"cover-swatch-{preset}" },
            };
            var check = new Border
            {
                Classes = { "cover-option-check" },
                IsVisible = false,
            };
            check.Child = new Icon
            {
                IconKey = "check",
                Classes = { "cover-option-check-icon" },
            };

            var content = new Grid();
            content.Children.Add(swatch);
            content.Children.Add(check);

            var button = new Button
            {
                Content = content,
                Tag = preset,
                Classes = { "cover-option" },
            };
            var displayName = PageHeaderView.CoverDisplayName(preset);
            AutomationProperties.SetName(button, $"{displayName} cover");
            ToolTip.SetTip(button, $"{displayName} cover");
            button.Click += OnOptionClick;
            PresetPanel.Children.Add(button);
            _options.Add(new CoverOption(preset, button, check));
        }
    }

    /// <summary>Raised when the user picks one of the cover presets.</summary>
    public event EventHandler<CoverSelectedEventArgs>? CoverSelected;

    /// <summary>The currently checked preset, or null when no cover is selected.</summary>
    public string? SelectedPreset => _selectedPreset;

    /// <summary>
    /// Checks the preset matching <paramref name="preset"/>, or clears the check when null or
    /// empty. Unknown values normalize to the default preset so legacy covers still show a
    /// sensible selection.
    /// </summary>
    public void SetSelectedPreset(string? preset)
    {
        var normalized = string.IsNullOrWhiteSpace(preset)
            ? null
            : PageHeaderView.NormalizeCoverPreset(preset);
        _selectedPreset = normalized;
        foreach (var option in _options)
        {
            var selected = string.Equals(option.Preset, normalized, StringComparison.Ordinal);
            option.Check.IsVisible = selected;
            if (selected)
            {
                option.Button.Classes.Add("selected");
            }
            else
            {
                option.Button.Classes.Remove("selected");
            }

            var displayName = PageHeaderView.CoverDisplayName(option.Preset);
            AutomationProperties.SetName(option.Button, $"{displayName} cover");
            AutomationProperties.SetHelpText(option.Button, selected ? "Selected cover" : "Choose cover");
        }
    }

    private void OnOptionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string preset })
        {
            SetSelectedPreset(preset);
            CoverSelected?.Invoke(this, new CoverSelectedEventArgs(preset));
        }
    }

    private sealed record CoverOption(string Preset, Button Button, Border Check);
}
