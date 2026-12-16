using CommunityToolkit.Mvvm.ComponentModel;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// One entry in the code language picker. <see cref="Value"/> is the storage value written
/// through <see cref="CodeBlockViewModel.SetCodeLanguage"/> (empty for Plain text) and
/// <see cref="DisplayName"/> is the label shown to the user.
/// </summary>
public sealed partial class CodeLanguageOption : ObservableObject
{
    public CodeLanguageOption(string value, string displayName)
    {
        Value = value;
        DisplayName = displayName;
    }

    /// <summary>Canonical storage value, or the empty string for Plain text.</summary>
    public string Value { get; }

    public string DisplayName { get; }

    public bool IsPlain => Value.Length == 0;

    [ObservableProperty]
    private bool _isSelected;
}
