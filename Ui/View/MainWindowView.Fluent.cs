using System;
using System.Windows;
using System.Windows.Media;
using _1RM.Service;

namespace _1RM.View
{
    public partial class MainWindowView
    {
        private readonly MainWindowBackdrop _backdrop = new();
        private FluentAppearanceService? _appearance;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _appearance = IoC.Get<FluentAppearanceService>();
            _appearance.Changed += ApplyWindowAppearance;
            ApplyWindowAppearance(this, EventArgs.Empty);
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_appearance != null) _appearance.Changed -= ApplyWindowAppearance;
            base.OnClosed(e);
        }

        private void ApplyWindowAppearance(object? sender, EventArgs args)
        {
            if (_backdrop.Apply(this, _appearance!.UsesDarkTheme))
                Background = Brushes.Transparent;
            else
                SetResourceReference(BackgroundProperty, "FluentCanvas");
        }
    }
}
