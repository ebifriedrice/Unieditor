using System.ComponentModel;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class BlockInsertMenuViewModelTests
{
    [Fact]
    public void ConstructorStartsWithFullCatalogAndFirstItemSelected()
    {
        var menu = new BlockInsertMenuViewModel();
        var catalog = BlockMenuCatalog.CreateDefault();

        Assert.Equal(catalog, menu.AllItems);
        Assert.Same(catalog[0], menu.AllItems[0]);
        Assert.Equal(catalog, menu.Items);
        Assert.Same(menu.AllItems[0], menu.Items[0]);
        Assert.Equal(string.Empty, menu.Query);
        Assert.Equal(0, menu.SelectedIndex);
        Assert.Same(catalog[0], menu.SelectedItem);
        Assert.Same(catalog[0], menu.SelectCurrent());
        Assert.True(menu.HasItems);
    }
}
