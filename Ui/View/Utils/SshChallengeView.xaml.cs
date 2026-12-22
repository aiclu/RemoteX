using System;
using System.Windows;
using System.Windows.Threading;
using _1RM.Service;

namespace _1RM.View.Utils;

public partial class SshChallengeView : Window
{
    internal SshChallengeView(SshChallengeViewModel model)
    {
        InitializeComponent();
        DataContext = model;
        IoC.TryGet<FluentAppearanceService>()?.ApplyPalette(Resources);
        MaxWidth = SystemParameters.WorkArea.Width;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
        timer.Tick += (_, _) => Close();
        Loaded += (_, _) => { Answer.Focus(); timer.Start(); };
        Closed += (_, _) => timer.Stop();
    }

    private void Confirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
