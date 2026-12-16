using Unieditor.Demo;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class DemoViewModelTests
{
    [Fact]
    public void DemoStartsWithQuietStatusAndVisibilityFollowsStatusChanges()
    {
        var model = new DemoViewModel();
        try
        {
            Assert.Equal(string.Empty, model.Status);
            Assert.False(model.HasStatus);

            var changed = new List<string?>();
            model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

            model.NewDocument();
            Assert.Contains("New", model.Status);
            Assert.True(model.HasStatus);
            Assert.Contains(nameof(DemoViewModel.Status), changed);
            Assert.Contains(nameof(DemoViewModel.HasStatus), changed);

            changed.Clear();
            model.ResetSample();
            Assert.Contains("restored", model.Status);
            Assert.True(model.HasStatus);

            Assert.False(model.LoadJson("not json"));
            Assert.Contains("Could not open JSON", model.Status);
            Assert.True(model.HasStatus);

            model.Status = string.Empty;
            Assert.False(model.HasStatus);
        }
        finally
        {
            model.Dispose();
        }
    }
}
