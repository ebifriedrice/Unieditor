using CommunityToolkit.Mvvm.Input;
using Unieditor.Core.Documents;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class BlockTypeItemViewModelTests
{
    [Fact]
    public void ExposesBlockMetadataAndRaisesNotificationsForFlagChanges()
    {
        var executions = 0;
        var command = new RelayCommand(() => executions++);
        var item = new BlockTypeItemViewModel(
            "heading2",
            "Heading 2",
            BlockTypes.Heading,
            2,
            command,
            "heading2");
        var changed = new List<string?>();
        item.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.Equal("heading2", item.Key);
        Assert.Equal("Heading 2", item.Label);
        Assert.Equal("heading2", item.IconKey);
        Assert.Equal(BlockTypes.Heading, item.Type);
        Assert.Equal(2, item.HeadingLevel);
        Assert.Same(command, item.Command);
        Assert.False(item.IsActive);
        Assert.True(item.IsEnabled);

        item.IsActive = true;
        item.IsEnabled = false;

        Assert.True(item.IsActive);
        Assert.False(item.IsEnabled);
        Assert.Contains(nameof(BlockTypeItemViewModel.IsActive), changed);
        Assert.Contains(nameof(BlockTypeItemViewModel.IsEnabled), changed);

        item.Command.Execute(null);

        Assert.Equal(1, executions);
    }

    [Fact]
    public void DefaultsIconKeyToKeyWhenNotProvided()
    {
        var item = new BlockTypeItemViewModel(
            "callout",
            "Callout",
            BlockTypes.Callout,
            null,
            new RelayCommand(() => { }));

        Assert.Equal("callout", item.IconKey);
    }
}
