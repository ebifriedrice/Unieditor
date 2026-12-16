using CommunityToolkit.Mvvm.Input;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class ToolbarItemViewModelTests
{
    [Fact]
    public void ExposesMetadataAndRaisesNotificationsForFlagChanges()
    {
        var executions = 0;
        var command = new RelayCommand(() => executions++);
        var parameter = new object();
        var item = new ToolbarItemViewModel("bold", "Bold", "Bold tooltip", command, parameter);
        var changed = new List<string?>();
        item.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.Equal("bold", item.Key);
        Assert.Equal("Bold", item.Label);
        Assert.Equal("Bold tooltip", item.ToolTip);
        Assert.Same(command, item.Command);
        Assert.Same(parameter, item.CommandParameter);
        Assert.False(item.IsActive);
        Assert.True(item.IsEnabled);

        item.IsActive = true;
        item.IsActive = true;
        item.IsEnabled = false;

        Assert.True(item.IsActive);
        Assert.False(item.IsEnabled);
        Assert.Single(changed, name => name == nameof(ToolbarItemViewModel.IsActive));
        Assert.Contains(nameof(ToolbarItemViewModel.IsEnabled), changed);

        item.Command.Execute(item.CommandParameter);

        Assert.Equal(1, executions);
    }
}
