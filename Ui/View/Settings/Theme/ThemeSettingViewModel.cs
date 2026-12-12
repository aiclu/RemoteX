using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using _1RM.Service;
using Shawn.Utils;
using Shawn.Utils.Wpf;

namespace _1RM.View.Settings.Theme
{
    public class ThemeSettingViewModel : NotifyPropertyChangedBase
    {
        private readonly ConfigurationService _configurationService;
        private readonly ThemeService _themeService;
        public _1RM.View.MainWindowViewModel Appearance => IoC.Get<_1RM.View.MainWindowViewModel>();

        public ThemeSettingViewModel(ConfigurationService configurationService, ThemeService themeService)
        {
            _configurationService = configurationService;
            _themeService = themeService;
            LoadSystemFonts();
        }



        public class FontSizeOption
        {
            public string Name { get; set; } = string.Empty;
            public int Size { get; set; }
        }

        public List<FontSizeOption> FontSizeOptions { get; set; } = new List<FontSizeOption>();
        public List<string> FontFamilies { get;  set; } = new();
        private void LoadSystemFonts()
        {
            FontFamilies = Fonts.SystemFontFamilies.OrderBy(f => f.Source).Select(fontFamily => fontFamily.Source).ToList();
            RaisePropertyChanged(nameof(FontFamilies));

            FontSizeOptions = new List<FontSizeOption>
            {
                new FontSizeOption { Name = "S", Size = 10 },
                new FontSizeOption { Name = "M", Size = 12 },
                new FontSizeOption { Name = "L", Size = 14 },
                new FontSizeOption { Name = "XL", Size = 16 },
                new FontSizeOption { Name = "XXL", Size = 18 },
                new FontSizeOption { Name = "XXXL", Size = 20 }
            };
            RaisePropertyChanged(nameof(FontSizeOptions));
        }

        public string FontFamily
        {
            get
            {
                var f = FontFamilies.FirstOrDefault(x => string.Equals(x, _configurationService.Theme.FontFamily, StringComparison.CurrentCultureIgnoreCase)) ??
                       FontFamilies.FirstOrDefault(x => x.EndsWith("YaHei", StringComparison.OrdinalIgnoreCase)) ??
                       FontFamilies.First();
                return f;
            }
            set
            {
                SetAndNotifyIfChanged(ref _configurationService.Theme.FontFamily, value);
                _themeService.ApplyTheme(_configurationService.Theme);
                _configurationService.Save();
            }
        }

        public FontSizeOption FontSize
        {
            get
            {
                return FontSizeOptions.FirstOrDefault(x => x.Size == _configurationService.Theme.FontSize) ??
                       FontSizeOptions.First();
            }
            set
            {
                var v = value.Size;
                if (v < 10)
                    v = 10;
                if (v > 20)
                    v = 20;
                _configurationService.Theme.FontSize = v;
                RaisePropertyChanged();
                _themeService.ApplyTheme(_configurationService.Theme);
                _configurationService.Save();
                IoC.Get<FluentAppearanceService>().NotifyChanged();
            }
        }


    }
}
