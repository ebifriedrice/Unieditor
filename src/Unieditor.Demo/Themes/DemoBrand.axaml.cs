using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Unieditor.Demo.Themes;

public partial class DemoBrand : ResourceDictionary
{
    public DemoBrand()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
