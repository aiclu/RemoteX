using System;
using System.Threading.Tasks;
using _1RM.Service;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows;
using Shawn.Utils;

namespace _1RM.View.Settings.General
{
    // Toggle only after verification, including keyboard and accessibility activation.
    internal sealed class VerificationSwitch : CheckBox
    {
        protected override void OnToggle() { }
    }

    public partial class GeneralSettingView : UserControl
    {
        public GeneralSettingView()
        {
            InitializeComponent();
            Loaded += LoadVerification;
        }

        private async void LoadVerification(object sender, RoutedEventArgs e)
        {
            if (DataContext is not GeneralSettingViewModel) return;
            Loaded -= LoadVerification;
            CbRequireWindowsPasswordBeforeSensitiveOperation.IsChecked = await Task.Run(SecondaryVerificationHelper.GetEnabled);
            CbRequireWindowsPasswordBeforeSensitiveOperation.IsEnabled = true;
        }

        private async void ChangeVerification(object sender, RoutedEventArgs e)
        {
            if (DataContext is not GeneralSettingViewModel || sender is not CheckBox toggle || !toggle.IsEnabled) return;
            toggle.IsEnabled = false;
            try
            {
                if (await SecondaryVerificationHelper.VerifyAsyncUi() == true)
                {
                    toggle.IsChecked = toggle.IsChecked != true;
                    SecondaryVerificationHelper.SetEnabled(toggle.IsChecked == true);
                }
            }
            finally
            {
                toggle.IsEnabled = true;
            }
        }
    }

    public class ConverterEnumLogLevel : IValueConverter
    {
        public object Convert(object? value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value == null)
                return 0;
            return (int)((SimpleLogHelper.EnumLogLevel)value);
        }

        public object? ConvertBack(object? value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value == null)
                return null;
            return (SimpleLogHelper.EnumLogLevel)(int.Parse(value.ToString() ?? "0"));
        }
    }
}
