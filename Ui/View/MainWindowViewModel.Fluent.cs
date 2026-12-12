using System;
using _1RM.Service;
using Shawn.Utils.Wpf;

namespace _1RM.View
{
    public partial class MainWindowViewModel
    {
        public string FluentTheme
        {
            get => FluentPreferences.NormalizeTheme(ConfigurationService.Theme.ColorMode);
            set
            {
                ConfigurationService.Theme.ColorMode = FluentPreferences.NormalizeTheme(value);
                RaisePropertyChanged();
                ConfigurationService.Save();
                IoC.Get<FluentAppearanceService>().NotifyChanged();
            }
        }

        private RelayCommand? _cmdFluentTheme;
        public RelayCommand CmdFluentTheme => _cmdFluentTheme ??= new RelayCommand(o => FluentTheme = o?.ToString() ?? "System");
    }
}
