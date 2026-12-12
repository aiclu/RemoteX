using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace _1RM.Service
{
    public class ThemeService
    {
        private readonly ResourceDictionary _appResourceDictionary;
        public ThemeService(ResourceDictionary appResourceDictionary, ThemeConfig theme)
        {
            _appResourceDictionary = appResourceDictionary;
            ApplyTheme(theme);
        }

        public void ApplyTheme(ThemeConfig theme)
        {
            FluentAppearanceService.ApplyColors(_appResourceDictionary, theme.ColorMode);
            _appResourceDictionary["GlobalFontFamily"] = GetFontFamily(theme.FontFamily);
            var size = Math.Clamp(theme.FontSize, 10, 20);
            _appResourceDictionary["GlobalFontSizeSmall"] = size - 2.0;
            _appResourceDictionary["GlobalFontSizeBody"] = (double)size;
            _appResourceDictionary["GlobalFontSizeSubtitle"] = Math.Min(20.0, size + 2);
            _appResourceDictionary["GlobalFontSizeTitle"] = Math.Min(20.0, size + 6);
        }

        private static FontFamily GetFontFamily(string name)
        {
            // set default font family
            var fontFamily = Fonts.SystemFontFamilies.FirstOrDefault(x => string.Equals(x.Source, name, StringComparison.CurrentCultureIgnoreCase));
            fontFamily ??= Fonts.SystemFontFamilies.FirstOrDefault(x => string.Equals(x.Source, "Microsoft YaHei", StringComparison.CurrentCultureIgnoreCase));
            fontFamily ??= Fonts.SystemFontFamilies.FirstOrDefault(x => x.Source.EndsWith("YaHei", StringComparison.OrdinalIgnoreCase));
            fontFamily ??= Fonts.SystemFontFamilies.FirstOrDefault(x => x.Source.IndexOf("YaHei", StringComparison.OrdinalIgnoreCase) >= 0);
            fontFamily ??= Fonts.SystemFontFamilies.FirstOrDefault(x => x.Source.IndexOf("雅黑", StringComparison.OrdinalIgnoreCase) >= 0);
            fontFamily ??= Fonts.SystemFontFamilies.FirstOrDefault(x => x.Source.IndexOf("雅黑", StringComparison.OrdinalIgnoreCase) >= 0);

            return fontFamily ?? Fonts.SystemFontFamilies.First();
        }
    }
}
