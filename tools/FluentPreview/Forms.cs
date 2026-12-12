using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using _1RM;
using _1RM.View.Settings.DataSource;
using RemoteX.UiTesting;

partial class Program
{
    static void RenderForms(bool dark, Type service)
    {
        var parent = (DataSourceViewModel)RuntimeHelpers.GetUninitializedObject(typeof(DataSourceViewModel));
        parent.SourceConfigs = new();
        foreach (var width in new[] { 480, 340 })
        {
            var pg = new PgsqlSettingView();
            pg.InitializeComponent();
            RenderSource(pg, new PgsqlSettingViewModel(parent), "PostgreSQL", width, dark, service);
            var mysql = new MysqlSettingView();
            mysql.InitializeComponent();
            RenderSource(mysql, new MysqlSettingViewModel(parent), "MySQL", width, dark, service);
            var sqlite = new SqliteSettingView();
            sqlite.InitializeComponent();
            RenderSource(sqlite, new SqliteSettingViewModel(parent), "SQLite", width, dark, service);
        }
        foreach (var width in new[] { 800, 480, 320 })
        {
            var editor = new _1RM.View.Editor.ServerEditorPageView();
            editor.InitializeComponent();
            var app = new _1RM.View.Editor.Forms.RdpAppFormView();
            var protocol = (ContentControl)editor.FindName("ProtocolForm");
            BindingOperations.ClearBinding(protocol, Stylet.Xaml.View.ModelProperty);
            var server = new _1RM.Model.Protocol.RdpApp { DisplayName = "RemoteApp" };
            var fixture = new EditorFixture { Server = server };
            fixture.SelectedProtocol = fixture.ProtocolList[1];
            editor.DataContext = fixture;
            app.DataContext = new { New = server };
            protocol.Content = app;
            var save = (Button)editor.FindName("ButtonSave");
            save.Content = IoC.Translate("Add");
            save.IsEnabled = false;
            var body = (ScrollViewer)editor.FindName("ScrollViewerMain");
            double X(string name) => ((FrameworkElement)app.FindName(name)).TranslatePoint(new Point(), app).X;
            var heading = (FrameworkElement)app.FindName("RemoteAppHeading");
            Render(editor, "Editor-RemoteApp", width, dark, service, width == 320 ? 20 : 12, () =>
            {
                body.ScrollToVerticalOffset(body.VerticalOffset + heading.TranslatePoint(new Point(), body).Y - 8);
                editor.UpdateLayout();
                var left = X("AppName");
                foreach (var name in new[] { "AppProgram", "AudioOutput", "AudioQualityInput", "AppOptionsFrame" })
                    if (Math.Abs(X(name) - left) > 1) throw new InvalidOperationException($"RemoteApp {name} starts at {X(name)} instead of {left}.");
                VerifyField((TextBox)app.FindName("AppName"));
            }, heightOverride: 528);
        }
    }

    static void VerifyField(TextBox input)
    {
        // Detached rendering cannot move keyboard focus. Exercise the same DP and actual IDataErrorInfo binding.
        var field = (FrameworkElement)input.Parent;
        var visited = (DependencyProperty)field.GetType().GetField("VisitedProperty")!.GetValue(null)!;
        var errors = LauncherFixture.Descendants<ItemsControl>(field).Single(x => x.Name == "Errors");
        if (!Validation.GetHasError(input) || errors.HasItems || Validation.GetErrorTemplate(input) != null)
            throw new InvalidOperationException("New required field must be invalid without an initial error decoration.");
        field.SetValue(visited, true);
        field.UpdateLayout();
        if (!errors.HasItems || errors.ActualHeight <= 0 || errors.TranslatePoint(new Point(), input).Y < input.ActualHeight)
            throw new InvalidOperationException("Validation must appear below the field after focus leaves.");
        input.SetCurrentValue(TextBox.TextProperty, "Demo");
        field.UpdateLayout();
        if (errors.HasItems || Validation.GetHasError(input))
            throw new InvalidOperationException("Corrected field still has errors.");
        field.SetValue(visited, false);
        input.SetCurrentValue(TextBox.TextProperty, "");
        field.UpdateLayout();
    }

    static void RenderSource(Window window, object model, string name, int width, bool dark, Type service)
    {
        // Use the real content without displaying a window or executing any connection or save commands.
        var view = (FrameworkElement)window.Content;
        window.Content = null;
        view.Resources.MergedDictionaries.Add(window.Resources);
        view.DataContext = model;
        view.VerticalAlignment = VerticalAlignment.Top;
        var sqlite = name == "SQLite";
        Render(view, "Editor-" + name, width, dark, service, width == 340 ? 16 : 12, () =>
        {
            var elements = LauncherFixture.Descendants<FrameworkElement>(view).ToList();
            FrameworkElement Find(string id) => elements.Single(x => x.Name == id);
            if (((Button)Find("SaveSource")).Command == null || Find("SaveSource").IsEnabled ||
                ((Button)Find("CancelSource")).Command == null || Find("CancelSource").Visibility != Visibility.Visible ||
                Find("Mask").Visibility != Visibility.Collapsed)
                throw new InvalidOperationException("Source actions or overlay are incorrect.");
            if (!sqlite)
            {
                var host = Find("TbHost");
                var port = Find("TbPort");
                if (((Button)Find("TestSource")).Command == null ||
                    (width == 480 ? Math.Abs(port.TranslatePoint(new Point(),host).Y) > 1 : port.TranslatePoint(new Point(),host).Y < host.ActualHeight))
                    throw new InvalidOperationException("Incorrect host/port layout or missing test command.");
            }
            VerifyField((TextBox)Find("TbName"));
            Console.WriteLine($"{name} actual height {view.ActualHeight}");
        }, heightOverride: sqlite ? 300 : width == 480 ? 478 : 600, bodyMaxHeight: 550);
        if (name == "PostgreSQL" && width == 480)
        {
            Render(view, "Editor-PostgreSQL-Validation", width, dark, service, 12, () =>
            {
                var input = LauncherFixture.Descendants<TextBox>(view).Single(x => x.Name == "TbName");
                var field = (FrameworkElement)input.Parent;
                field.SetValue((DependencyProperty)field.GetType().GetField("VisitedProperty")!.GetValue(null)!, true);
            }, heightOverride: 500, bodyMaxHeight: 430);
        }
        window.Close();
    }
}
