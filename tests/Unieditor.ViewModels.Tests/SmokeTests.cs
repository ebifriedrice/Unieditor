using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void ViewModelsAssemblyAndMvvmToolkitLoad()
    {
        var assembly = Assembly.Load("Unieditor.ViewModels");

        Assert.Equal("Unieditor.ViewModels", assembly.GetName().Name);
        Assert.Equal("CommunityToolkit.Mvvm", typeof(ObservableObject).Assembly.GetName().Name);
    }
}
