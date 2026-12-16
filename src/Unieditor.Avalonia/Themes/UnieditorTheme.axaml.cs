using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace Unieditor.Avalonia.Themes;

public partial class UnieditorTheme : ResourceDictionary
{
    internal static FontFamily ResolveEmojiFontFamily(bool isAndroid, FontFamily configured)
    {
        return isAndroid ? FontFamily.Default : configured;
    }

    public UnieditorTheme()
    {
        AvaloniaXamlLoader.Load(this);
        if (TryGetResource("UnieditorEmojiFontFamily", null, out var emojiFont) &&
            emojiFont is FontFamily configuredEmojiFont)
        {
            this["UnieditorEmojiFontFamily"] = ResolveEmojiFontFamily(
                OperatingSystem.IsAndroid(),
                configuredEmojiFont);
        }
    }
}
