using System.Reflection;
using Unieditor.ViewModels;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void ViewModelAssemblyReferencesCoreAndToolkitButNotAvalonia()
    {
        var assembly = typeof(EditorViewModel).Assembly;
        var references = assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .ToArray();

        Assert.Contains("Unieditor.Core", references);
        Assert.Contains("CommunityToolkit.Mvvm", references);
        Assert.DoesNotContain(
            references,
            name => name.StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            assembly.GetTypes(),
            type => (type.Namespace ?? string.Empty).StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase));
    }
}
