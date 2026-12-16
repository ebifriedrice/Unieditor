using System.ComponentModel;
using Avalonia.Controls;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.Avalonia.Views;

public partial class HeadingBlockView : UserControl
{
    private static readonly string[] LevelClasses =
    {
        "heading-1",
        "heading-2",
        "heading-3",
        "heading-4",
        "heading-5",
        "heading-6",
    };

    private HeadingBlockViewModel? _subscribed;

    public HeadingBlockView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += (_, _) => Subscribe();
        DetachedFromVisualTree += (_, _) => Unsubscribe();
        ApplyLevelClasses();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        Unsubscribe();
        ApplyLevelClasses();
        Subscribe();
    }

    private void Subscribe()
    {
        if (_subscribed is not null)
        {
            return;
        }

        _subscribed = DataContext as HeadingBlockViewModel;
        if (_subscribed is not null)
        {
            _subscribed.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void Unsubscribe()
    {
        if (_subscribed is null)
        {
            return;
        }

        _subscribed.PropertyChanged -= OnViewModelPropertyChanged;
        _subscribed = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HeadingBlockViewModel.Level))
        {
            ApplyLevelClasses();
        }
    }

    private void ApplyLevelClasses()
    {
        var level = DataContext is HeadingBlockViewModel heading ? Math.Clamp(heading.Level, 1, 6) : 1;
        for (var i = 0; i < LevelClasses.Length; i++)
        {
            var name = LevelClasses[i];
            if (i + 1 == level)
            {
                if (!Classes.Contains(name))
                {
                    Classes.Add(name);
                }
            }
            else
            {
                Classes.Remove(name);
            }
        }
    }
}
