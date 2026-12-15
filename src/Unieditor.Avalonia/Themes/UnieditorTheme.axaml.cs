using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Unieditor.Avalonia.Themes;

public partial class UnieditorTheme : ResourceDictionary
{
    public UnieditorTheme()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
