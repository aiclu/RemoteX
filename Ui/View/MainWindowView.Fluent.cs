using System.Windows.Controls;
using System.Windows.Media;

namespace _1RM.View
{
    public partial class MainWindowView
    {
        // Scope colors to the title bar and system buttons, never to editor/dialog resources.
        internal void ApplyFluentChrome(Brush canvas, Brush text, Brush hover)
        {
            MainChrome.Background = canvas;

            foreach (var element in new System.Windows.FrameworkElement[] { WinTitleBar, ChromeButtons })
            {
                element.Resources["PrimaryMidBrush"] = canvas;
                element.Resources["PrimaryDarkBrush"] = canvas;
                element.Resources["PrimaryLightBrush"] = hover;
                element.Resources["PrimaryTextBrush"] = text;
            }
        }
    }
}
