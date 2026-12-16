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

    [Fact]
    public void FilteringMatchesKeywordTitleDescriptionAndGroupInStableCatalogOrder()
    {
        var menu = new BlockInsertMenuViewModel();
        var all = menu.AllItems;

        menu.SetQuery("head");
        Assert.Equal(
            [BlockInsertKind.Heading1, BlockInsertKind.Heading2, BlockInsertKind.Heading3],
            menu.Items.Select(item => item.Kind));
        Assert.All(menu.Items, item => Assert.Contains(item, all));

        menu.SetQuery("bullet");
        Assert.Equal([BlockInsertKind.BulletedList], menu.Items.Select(item => item.Kind));

        menu.SetQuery("todo");
        Assert.Equal([BlockInsertKind.TodoList], menu.Items.Select(item => item.Kind));

        menu.SetQuery("task");
        Assert.Equal([BlockInsertKind.TodoList], menu.Items.Select(item => item.Kind));

        menu.SetQuery("columns");
        Assert.Equal(
            [BlockInsertKind.Columns2, BlockInsertKind.Columns3],
            menu.Items.Select(item => item.Kind));

        menu.SetQuery("column");
        Assert.Equal(
            [BlockInsertKind.Columns2, BlockInsertKind.Columns3],
            menu.Items.Select(item => item.Kind));

        menu.SetQuery("code");
        Assert.Equal([BlockInsertKind.CodeBlock], menu.Items.Select(item => item.Kind));

        menu.SetQuery("snippet");
        Assert.Equal([BlockInsertKind.CodeBlock], menu.Items.Select(item => item.Kind));

        menu.SetQuery("equation");
        Assert.Equal([BlockInsertKind.MathBlock], menu.Items.Select(item => item.Kind));

        menu.SetQuery("latex");
        Assert.Equal([BlockInsertKind.MathBlock], menu.Items.Select(item => item.Kind));

        menu.SetQuery("hr");
        Assert.Equal([BlockInsertKind.Divider], menu.Items.Select(item => item.Kind));

        menu.SetQuery("note");
        Assert.Equal([BlockInsertKind.Callout], menu.Items.Select(item => item.Kind));

        menu.SetQuery("layout");
        Assert.Equal(
            [
                BlockInsertKind.Callout,
                BlockInsertKind.CodeBlock,
                BlockInsertKind.MathBlock,
                BlockInsertKind.Columns2,
                BlockInsertKind.Columns3,
                BlockInsertKind.Image,
                BlockInsertKind.File,
            ],
            menu.Items.Select(item => item.Kind));
        Assert.All(menu.Items, item => Assert.Contains(item, all));
    }

    [Fact]
    public void FilteringIsCaseInsensitiveTrimsQueryAndRequiresEveryToken()
    {
        var menu = new BlockInsertMenuViewModel();

        menu.SetQuery("  HEADING 2  ");
        Assert.Equal("  HEADING 2  ", menu.Query);
        Assert.Equal([BlockInsertKind.Heading2], menu.Items.Select(item => item.Kind));

        menu.SetQuery("2 CoL");
        Assert.Equal([BlockInsertKind.Columns2], menu.Items.Select(item => item.Kind));

        menu.SetQuery("media code");
        Assert.Equal([BlockInsertKind.CodeBlock], menu.Items.Select(item => item.Kind));

        menu.SetQuery("basic heading");
        Assert.Equal(
            [BlockInsertKind.Heading1, BlockInsertKind.Heading2, BlockInsertKind.Heading3],
            menu.Items.Select(item => item.Kind));

        menu.SetQuery("heading callout");
        Assert.Empty(menu.Items);
        Assert.Equal(-1, menu.SelectedIndex);

        menu.SetQuery("   ");
        Assert.Equal(menu.AllItems, menu.Items);
        Assert.Equal(0, menu.SelectedIndex);
    }

    [Fact]
    public void NoResultsClearsSelectionAndIgnoresSelectionMovement()
    {
        var menu = new BlockInsertMenuViewModel();
        menu.SetQuery("head");
        menu.MoveSelection(1);
        Assert.Equal(1, menu.SelectedIndex);

        menu.SetQuery("zzzz");

        Assert.Empty(menu.Items);
        Assert.False(menu.HasItems);
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.Null(menu.SelectedItem);
        Assert.Null(menu.SelectCurrent());

        menu.MoveSelection(1);
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.Null(menu.SelectedItem);

        menu.MoveSelection(-1);
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.Null(menu.SelectedItem);
    }

    [Fact]
    public void MoveSelectionWrapsAcrossFullAndFilteredCatalogsWithoutChangingQuery()
    {
        var menu = new BlockInsertMenuViewModel();
        var count = menu.AllItems.Count;

        menu.MoveSelection(1);
        Assert.Equal(1, menu.SelectedIndex);
        menu.MoveSelection(-1);
        Assert.Equal(0, menu.SelectedIndex);
        menu.MoveSelection(-1);
        Assert.Equal(count - 1, menu.SelectedIndex);
        menu.MoveSelection(1);
        Assert.Equal(0, menu.SelectedIndex);
        menu.MoveSelection(count * 2 + 1);
        Assert.Equal(1, menu.SelectedIndex);
        menu.MoveSelection(-(count * 2 + 1));
        Assert.Equal(0, menu.SelectedIndex);
        menu.MoveSelection(0);
        Assert.Equal(0, menu.SelectedIndex);

        menu.SetQuery("head");
        Assert.Equal(0, menu.SelectedIndex);
        menu.MoveSelection(-1);
        Assert.Equal(2, menu.SelectedIndex);
        Assert.Equal(BlockInsertKind.Heading3, menu.SelectedItem?.Kind);
        menu.MoveSelection(1);
        Assert.Equal(0, menu.SelectedIndex);
        Assert.Equal(BlockInsertKind.Heading1, menu.SelectedItem?.Kind);
        menu.MoveSelection(5);
        Assert.Equal(2, menu.SelectedIndex);
        Assert.Equal(BlockInsertKind.Heading3, menu.SelectedItem?.Kind);
        Assert.Equal("head", menu.Query);

        var current = menu.SelectCurrent();
        Assert.Equal(BlockInsertKind.Heading3, current?.Kind);
        Assert.Equal(2, menu.SelectedIndex);
        Assert.Equal("head", menu.Query);
        Assert.Equal(3, menu.Items.Count);
    }

    [Fact]
    public void OpenAndCloseResetQueryFilterAndSelection()
    {
        var menu = new BlockInsertMenuViewModel();
        var all = menu.AllItems;
        var first = all[0];

        menu.Open("head");
        Assert.Equal("head", menu.Query);
        Assert.Equal(
            [BlockInsertKind.Heading1, BlockInsertKind.Heading2, BlockInsertKind.Heading3],
            menu.Items.Select(item => item.Kind));
        Assert.Equal(0, menu.SelectedIndex);
        Assert.Equal(BlockInsertKind.Heading1, menu.SelectedItem?.Kind);

        menu.MoveSelection(1);
        Assert.Equal(BlockInsertKind.Heading2, menu.SelectedItem?.Kind);

        menu.Open();
        Assert.Equal(string.Empty, menu.Query);
        Assert.Equal(all, menu.Items);
        Assert.Equal(0, menu.SelectedIndex);
        Assert.Same(first, menu.SelectedItem);
        Assert.True(menu.HasItems);

        menu.SetQuery("columns");
        menu.MoveSelection(1);
        Assert.Equal(BlockInsertKind.Columns3, menu.SelectedItem?.Kind);

        menu.Close();
        Assert.Equal(string.Empty, menu.Query);
        Assert.Equal(all, menu.Items);
        Assert.Equal(0, menu.SelectedIndex);
        Assert.Same(first, menu.SelectedItem);
        Assert.True(menu.HasItems);

        menu.Open("zzzz");
        Assert.Empty(menu.Items);
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.Null(menu.SelectedItem);
        Assert.False(menu.HasItems);

        menu.Open();
        Assert.Equal(all, menu.Items);
        Assert.Equal(0, menu.SelectedIndex);
        Assert.Same(first, menu.SelectedItem);
        Assert.True(menu.HasItems);
    }

    [Fact]
    public void SetQueryResetsSelectionOnChangeAndPropertySetterRoutesThroughFiltering()
    {
        var menu = new BlockInsertMenuViewModel();
        menu.Open("head");
        menu.MoveSelection(1);
        Assert.Equal(BlockInsertKind.Heading2, menu.SelectedItem?.Kind);

        menu.SetQuery("head");
        Assert.Equal(1, menu.SelectedIndex);
        Assert.Equal(BlockInsertKind.Heading2, menu.SelectedItem?.Kind);

        menu.Query = "bullet";
        Assert.Equal("bullet", menu.Query);
        Assert.Equal([BlockInsertKind.BulletedList], menu.Items.Select(item => item.Kind));
        Assert.Equal(0, menu.SelectedIndex);

        menu.Query = "columns";
        menu.MoveSelection(1);
        Assert.Equal(BlockInsertKind.Columns3, menu.SelectedItem?.Kind);
        menu.Query = "columns";
        Assert.Equal(1, menu.SelectedIndex);

        menu.Query = "zzzz";
        Assert.Empty(menu.Items);
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.Null(menu.SelectedItem);

        menu.SetQuery(null);
        Assert.Equal(string.Empty, menu.Query);
        Assert.Equal(menu.AllItems, menu.Items);
        Assert.Equal(0, menu.SelectedIndex);
    }

    [Fact]
    public void SelectionAndQueryChangesRaiseObservablePropertyNotifications()
    {
        var menu = new BlockInsertMenuViewModel();
        var changed = new List<string?>();
        menu.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        menu.MoveSelection(1);

        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedIndex), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedItem), changed);
        Assert.Same(menu.AllItems[1], menu.SelectedItem);

        changed.Clear();
        menu.SetQuery("head");

        Assert.Contains(nameof(BlockInsertMenuViewModel.Query), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.Items), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.HasItems), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedIndex), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedItem), changed);
        Assert.Same(menu.AllItems[1], menu.SelectedItem);

        changed.Clear();
        menu.SetQuery("zzzz");

        Assert.Contains(nameof(BlockInsertMenuViewModel.Items), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.HasItems), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedIndex), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedItem), changed);
        Assert.Null(menu.SelectedItem);

        changed.Clear();
        menu.Open();

        Assert.Contains(nameof(BlockInsertMenuViewModel.Query), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.Items), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.HasItems), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedIndex), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedItem), changed);
        Assert.Same(menu.AllItems[0], menu.SelectedItem);
    }

    [Fact]
    public void EmptyCatalogKeepsSelectionEmptyAcrossOpenCloseAndMovement()
    {
        var menu = new BlockInsertMenuViewModel([]);

        Assert.Empty(menu.AllItems);
        Assert.Empty(menu.Items);
        Assert.False(menu.HasItems);
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.Null(menu.SelectedItem);
        Assert.Null(menu.SelectCurrent());

        menu.MoveSelection(1);
        Assert.Equal(-1, menu.SelectedIndex);
        menu.Open();
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.False(menu.HasItems);
        menu.SetQuery("head");
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.Empty(menu.Items);
        menu.Close();
        Assert.Equal(string.Empty, menu.Query);
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.Empty(menu.Items);
        Assert.False(menu.HasItems);
    }

    [Fact]
    public void SelectedIndexSetterClampsToItemRangeAndNotifiesSelectedItem()
    {
        var menu = new BlockInsertMenuViewModel();
        var changed = new List<string?>();
        menu.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        menu.SelectedIndex = 2;
        Assert.Equal(2, menu.SelectedIndex);
        Assert.Same(menu.AllItems[2], menu.SelectedItem);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedIndex), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedItem), changed);

        changed.Clear();
        menu.SelectedIndex = 999;
        Assert.Equal(menu.AllItems.Count - 1, menu.SelectedIndex);
        Assert.Same(menu.AllItems[^1], menu.SelectedItem);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedIndex), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedItem), changed);

        changed.Clear();
        menu.SelectedIndex = -10;
        Assert.Equal(-1, menu.SelectedIndex);
        Assert.Null(menu.SelectedItem);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedIndex), changed);
        Assert.Contains(nameof(BlockInsertMenuViewModel.SelectedItem), changed);

        var empty = new BlockInsertMenuViewModel([]);
        empty.SelectedIndex = 3;
        Assert.Equal(-1, empty.SelectedIndex);
        Assert.Null(empty.SelectedItem);
    }
}
