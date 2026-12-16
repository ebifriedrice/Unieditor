using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Themes;
using Unieditor.Avalonia.Views;
using Unieditor.ViewModels;

namespace Unieditor.Avalonia.Tests;

internal static class TestThemeSupport
{
    private static readonly Uri BaseUri = new("avares://Unieditor.Avalonia/");

    public static void ApplyTheme(Window window, ResourceDictionary? overrides = null)
    {
        window.Resources.MergedDictionaries.Add(new UnieditorTheme());
        window.Resources.MergedDictionaries.Add(new ResourceInclude(BaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorIcons.axaml"),
        });
        if (overrides is not null)
        {
            window.Resources.MergedDictionaries.Add(overrides);
        }

        window.Styles.Add(new FluentTheme());
        window.Styles.Add(new StyleInclude(BaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorControls.axaml"),
        });
        window.Styles.Add(new StyleInclude(BaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorBlockStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(BaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorFileStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(BaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorToolbarStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(BaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorOverlayStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(BaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorMobileStyles.axaml"),
        });
    }

    public static Window ShowSurface(
        EditorSurface surface,
        double width = 800,
        double height = 600,
        ResourceDictionary? overrides = null)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        ApplyTheme(window, overrides);
        window.Content = surface;
        window.Show();
        surface.UpdateLayout();
        return window;
    }

    public static Window ShowEditor(
        EditorViewModel editor,
        BlockViewRegistry? viewRegistry = null,
        double width = 800,
        double height = 600,
        ResourceDictionary? overrides = null)
    {
        var surface = new EditorSurface
        {
            Editor = editor,
            ViewRegistry = viewRegistry,
        };
        return ShowSurface(surface, width, height, overrides);
    }

    public static Window ShowView(
        UnieditorView view,
        double width = 800,
        double height = 600,
        ResourceDictionary? overrides = null)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        ApplyTheme(window, overrides);
        window.Content = view;
        window.Show();
        view.UpdateLayout();
        return window;
    }

    public static Window ShowUnieditor(
        EditorViewModel editor,
        BlockViewRegistry? viewRegistry = null,
        double width = 800,
        double height = 600,
        ResourceDictionary? overrides = null)
    {
        var view = new UnieditorView
        {
            Editor = editor,
            ViewRegistry = viewRegistry,
        };
        return ShowView(view, width, height, overrides);
    }
}
