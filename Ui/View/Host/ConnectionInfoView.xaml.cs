using Shawn.Utils.WpfResources.Theme.Styles;
using System;
using System.Globalization;
using System.Linq;
using System.Windows.Data;

namespace _1RM.View.Host
{
    public partial class ConnectionInfoView : WindowChromeBase
    {
        public ConnectionInfoView()
        {
            InitializeComponent();
        }
    }

    internal sealed class ConnectionSectionExpandedConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var unavailable = IoC.Translate("Unavailable");
            return value is ConnectionInfoSection section && section.Rows.Any(row => row.Value != unavailable);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => Binding.DoNothing;
    }
}
