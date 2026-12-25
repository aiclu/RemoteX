using System;
using _1RM.Service;
using _1RM.Utils;

namespace _1RM.View.Settings;

internal static class ScoopPathWarning
{
    internal static string? Check(string path, object? owner = null)
    {
        if (!ScoopInstallation.IsManaged) return path;
        var profile = AppPathHelper.Instance.BaseDirPath;
        return ScoopInstallation.ResolveSelection(path, AppContext.BaseDirectory, profile, selected =>
            MessageBoxHelper.Confirm(
                IoC.Translate("scoop_path_warning") + Environment.NewLine + selected +
                Environment.NewLine + Environment.NewLine + IoC.Translate("scoop_path_suggestion") +
                Environment.NewLine + profile,
                IoC.Translate("scoop_use_path"), IoC.Translate("Cancel"), ownerViewModel: owner));
    }
}
