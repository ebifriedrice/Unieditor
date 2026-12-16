using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

public sealed class CodeLanguageSelectedEventArgs : EventArgs
{
    public CodeLanguageSelectedEventArgs(string value)
    {
        Value = value;
    }

    /// <summary>Canonical storage value for the chosen language, or empty for Plain text.</summary>
    public string Value { get; }
}

/// <summary>
/// Reusable code language picker shown inside the code block flyout. Options come from the
/// bound <see cref="CodeBlockViewModel.LanguageOptions"/> in catalog order, each rendered as
/// an accessible button with a check indicator for the active language. Keyboard arrows move
/// focus, Enter activates the focused option, and Escape raises <see cref="DismissRequested"/>;
/// the host owns the flyout lifecycle and the document mutation.
/// </summary>
public partial class CodeLanguagePickerView : UserControl
{
    private readonly List<Button> _buttons = [];

    public CodeLanguagePickerView()
    {
        InitializeComponent();
    }

    public event EventHandler<CodeLanguageSelectedEventArgs>? LanguageSelected;

    public event EventHandler? DismissRequested;

    /// <summary>Number of option buttons currently built from the last bound view model.</summary>
    public int OptionCount => _buttons.Count;

    /// <summary>
    /// Rebuilds the option list from <paramref name="block"/> and marks the current selection.
    /// Called by the hosting view whenever its flyout opens.
    /// </summary>
    public void ShowOptions(CodeBlockViewModel block)
    {
        ArgumentNullException.ThrowIfNull(block);
        _buttons.Clear();
        OptionsPanel.Children.Clear();

        foreach (var option in block.LanguageOptions)
        {
            var label = new TextBlock
            {
                Text = option.DisplayName,
                Classes = { "code-language-option-label" },
            };
            var check = new Icon
            {
                IconKey = "check",
                Size = 14,
                IsVisible = option.IsSelected,
                Classes = { "code-language-option-check" },
            };
            AutomationProperties.SetName(check, string.Empty);
            Grid.SetColumn(label, 0);
            Grid.SetColumn(check, 1);

            var content = new Grid
            {
                Classes = { "code-language-option-content" },
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            };
            content.Children.Add(label);
            content.Children.Add(check);

            var button = new Button
            {
                Content = content,
                Tag = option,
                Classes = { "code-language-option" },
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            if (option.IsSelected)
            {
                button.Classes.Add("selected");
                AutomationProperties.SetHelpText(button, "Current language");
            }

            AutomationProperties.SetName(button, option.DisplayName);
            button.Click += OnOptionClick;
            OptionsPanel.Children.Add(button);
            _buttons.Add(button);
        }
    }

    /// <summary>Focuses the selected language button, or the first option when none is selected.</summary>
    public void FocusSelected()
    {
        var target = _buttons.FirstOrDefault(button => button.Classes.Contains("selected")) ??
            _buttons.FirstOrDefault();
        target?.Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DismissRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (_buttons.Count > 0 && e.Key is Key.Enter or Key.Space)
        {
            var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Button;
            if (focused is not null &&
                _buttons.Contains(focused) &&
                focused.Tag is CodeLanguageOption option)
            {
                e.Handled = true;
                LanguageSelected?.Invoke(this, new CodeLanguageSelectedEventArgs(option.Value));
                return;
            }
        }

        if (_buttons.Count > 0 && e.Key is Key.Down or Key.Up or Key.Home or Key.End)
        {
            var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Button;
            var current = focused is not null ? _buttons.IndexOf(focused) : -1;
            var next = e.Key switch
            {
                Key.Home => 0,
                Key.End => _buttons.Count - 1,
                Key.Up => current <= 0 ? _buttons.Count - 1 : current - 1,
                _ => current < 0 || current >= _buttons.Count - 1 ? 0 : current + 1,
            };
            _buttons[next].Focus();
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    private void OnOptionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CodeLanguageOption option })
        {
            LanguageSelected?.Invoke(this, new CodeLanguageSelectedEventArgs(option.Value));
        }
    }
}
