using System.Reflection;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void CoreAssemblyLoads()
    {
        var assembly = Assembly.Load("Unieditor.Core");

        Assert.Equal("Unieditor.Core", assembly.GetName().Name);
    }
}
