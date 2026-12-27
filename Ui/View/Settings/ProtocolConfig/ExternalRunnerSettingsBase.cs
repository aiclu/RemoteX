using System;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.CodeCompletion;
using _1RM.Controls;
using _1RM.Service;
using System.Windows;

namespace _1RM.View.Settings.ProtocolConfig;

public abstract class ExternalRunnerSettingsBase : UserControl
{
    private CompletionWindow? _completionWindow;
    protected ExternalRunnerSettingsBase()
    {
        // The converter can construct a view model before its page is displayed.
        // Subscribe only while this control is displaying that runner.
        Loaded += (_, _) => (DataContext as ExternalRunnerSettingsViewModel)?.Attach();
        Unloaded += (_, _) => (DataContext as ExternalRunnerSettingsViewModel)?.Dispose();
        DataContextChanged += (_, args) =>
        {
            (args.OldValue as ExternalRunnerSettingsViewModel)?.Dispose();
            if (IsLoaded) (args.NewValue as ExternalRunnerSettingsViewModel)?.Attach();
        };
    }

    public void InitBindableAvalonEditor(BindableAvalonEditor avalonEditor)
    {
        avalonEditor.SyntaxHighlighting = null;
        avalonEditor.SetResourceReference(Control.ForegroundProperty, "BackgroundTextBrush");
        avalonEditor.Unloaded += (_, _) => _completionWindow?.Close();
        avalonEditor.GotFocus += (sender, args) =>
        {
            _completionWindow?.Close();
            _completionWindow = null;
        };

        avalonEditor.TextArea.TextEntering += (sender, args) =>
        {
            if (args.Text.IndexOf("\n", StringComparison.Ordinal) >= 0
                || args.Text.IndexOf("\r", StringComparison.Ordinal) >= 0)
                args.Handled = true;
        };

        avalonEditor.TextArea.TextEntered += (sender, e) =>
        {
            if (sender is ICSharpCode.AvalonEdit.Editing.TextArea textArea && this.DataContext is ExternalRunnerSettingsViewModel vm)
            {
                string s = string.Empty;
                if (e.Text == "%")
                {
                    s = "%";
                }

                if (string.IsNullOrEmpty(s) == false)
                {
                    var list = _completionWindow != null ? 
                        (from completionData in _completionWindow.CompletionList.CompletionData where completionData.Text.StartsWith(s, StringComparison.OrdinalIgnoreCase) select completionData.Text).ToList() 
                        : vm.ExternalRunner.MarcoNames;
                    if (list.Count > 0)
                    {
                        _completionWindow?.Close();
                        _completionWindow = new CompletionWindow(textArea)
                        {
                            CloseWhenCaretAtBeginning = true,
                            CloseAutomatically = true,
                            BorderThickness = new System.Windows.Thickness(0),
                            Background = (App.ResourceDictionary?["BackgroundBrush"] as Brush) ?? Brushes.White,
                            Foreground = (App.ResourceDictionary?["BackgroundTextBrush"] as Brush) ?? Brushes.Black,
                            ResizeMode = ResizeMode.NoResize,
                            WindowStyle = WindowStyle.None,
                        };
                        var completionData = _completionWindow.CompletionList.CompletionData;
                        foreach (var marcoName in list)
                        {
                            completionData.Add(new MarcoCompletionData(marcoName));
                        }
                        _completionWindow.Show();
                        _completionWindow.Closed += (o, args) => _completionWindow = null;
                        return;
                    }
                }
            }

            _completionWindow?.Close();
        };
    }
}
