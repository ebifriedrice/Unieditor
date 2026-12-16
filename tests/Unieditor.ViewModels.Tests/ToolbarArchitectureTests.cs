using System.Reflection;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class ToolbarArchitectureTests
{
    [Fact]
    public void ToolbarModelsExposeNoAvaloniaTypes()
    {
        var assembly = typeof(SelectionToolbarViewModel).Assembly;
        Assert.DoesNotContain(
            assembly.GetReferencedAssemblies(),
            reference => (reference.Name ?? string.Empty).StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase));

        Type[] toolbarTypes =
        [
            typeof(ToolbarItemViewModel),
            typeof(BlockTypeItemViewModel),
            typeof(ColorSwatchViewModel),
            typeof(ColorMenuTarget),
            typeof(ColorSelectionState),
            typeof(SelectionToolbarViewModel),
        ];
        foreach (var type in toolbarTypes)
        {
            Assert.Equal("Unieditor.ViewModels.Toolbar", type.Namespace);
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                AssertNotAvalonia(property.PropertyType);
            }

            foreach (var constructor in type.GetConstructors())
            {
                foreach (var parameter in constructor.GetParameters())
                {
                    AssertNotAvalonia(parameter.ParameterType);
                }
            }

            foreach (var method in type.GetMethods(
                         BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                AssertNotAvalonia(method.ReturnType);
                foreach (var parameter in method.GetParameters())
                {
                    AssertNotAvalonia(parameter.ParameterType);
                }
            }
        }
    }

    private static void AssertNotAvalonia(Type type)
    {
        Assert.DoesNotContain(
            "Avalonia",
            type.FullName ?? type.Name,
            StringComparison.OrdinalIgnoreCase);
        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                AssertNotAvalonia(argument);
            }
        }
    }
}
