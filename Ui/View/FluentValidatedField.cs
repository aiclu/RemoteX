using System.Windows;
using System.Windows.Controls;

namespace _1RM.View;

// Keep WPF validation and command availability live, but don't flag a blank form on first open.
internal sealed class FluentValidatedField : ContentControl
{
    public static readonly DependencyProperty VisitedProperty = DependencyProperty.Register(
        nameof(Visited), typeof(bool), typeof(FluentValidatedField), new PropertyMetadata(false));

    public bool Visited
    {
        get => (bool)GetValue(VisitedProperty);
        private set => SetValue(VisitedProperty, value);
    }

    public FluentValidatedField()
    {
        DataContextChanged += (_, _) => Visited = false;
        IsKeyboardFocusWithinChanged += (_, args) =>
        {
            if (!(bool)args.NewValue) Visited = true;
        };
    }
}
