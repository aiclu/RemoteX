using System;
using _1RM.Model.ProtocolRunner;
using Shawn.Utils.Interface;

namespace _1RM.View.Settings.ProtocolConfig;

public class ExternalSshRunnerSettingsViewModel : ExternalRunnerSettingsViewModel
{
    public ExternalSshRunnerSettingsViewModel(ExternalRunnerForSSH externalRunner, ILanguageService languageService)
        : base(externalRunner, languageService) { }

    internal ExternalSshRunnerSettingsViewModel(ExternalRunnerForSSH externalRunner, Action save)
        : base(externalRunner, save) { }

    public ExternalRunnerForSSH ExternalRunnerForSSH => (ExternalRunnerForSSH)ExternalRunner;
}
