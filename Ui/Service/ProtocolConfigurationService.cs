using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using _1RM.Model;
using _1RM.Model.Protocol;
using _1RM.Model.Protocol.Base;
using _1RM.Model.ProtocolRunner;
using _1RM.Model.ProtocolRunner.Default;
using Shawn.Utils;
using _1RM.Utils;
using _1RM.Utils.Tracing;

namespace _1RM.Service
{
    public class ProtocolConfigurationService
    {
        public Dictionary<string, ProtocolSettings> ProtocolConfigs { get; } = new Dictionary<string, ProtocolSettings>();


        private static List<string> _customProtocolBlackList = new List<string>();
        /// <summary>
        /// Protocol name in this list can not be custom
        /// </summary>
        public static List<string> CustomProtocolBlackList
        {
            get
            {
                if (_customProtocolBlackList.Count == 0)
                {
                    var protocolList = ProtocolBase.GetAllSubInstance();
                    var names = protocolList.Select(x => x.Protocol);
                    _customProtocolBlackList = names.ToList();
                }
                return _customProtocolBlackList;
            }
        }


        public ProtocolConfigurationService()
        {
            if (Directory.Exists(AppPathHelper.Instance.ProtocolRunnerDirPath) == false)
                Directory.CreateDirectory(AppPathHelper.Instance.ProtocolRunnerDirPath);
            Load(AppPathHelper.Instance.ProtocolRunnerDirPath);
        }


        private void Load(string protocolFolderName)
        {
            // build-in protocol
            ProtocolConfigs.Add(VNC.ProtocolName, InitProtocol(protocolFolderName, new VNC(), new InternalDefaultRunner(VNC.ProtocolName), $"Built-in VNC"));
            ProtocolConfigs.Add(SSH.ProtocolName, InitProtocol(protocolFolderName, new SSH(), new RustSshRunner(SSH.ProtocolName), RustSshRunner.Name));
            ProtocolConfigs.Add(Telnet.ProtocolName, InitProtocol(protocolFolderName, new Telnet(), new RustTelnetRunner(Telnet.ProtocolName), RustTelnetRunner.Name));
            ProtocolConfigs.Add(Serial.ProtocolName, InitProtocol(protocolFolderName, new Serial(), new RustSerialRunner(Serial.ProtocolName), RustSerialRunner.Name));
            ProtocolConfigs.Add(SFTP.ProtocolName, InitProtocol(protocolFolderName, new SFTP(), new InternalDefaultRunner(SFTP.ProtocolName), $"Built-in SFTP"));
            ProtocolConfigs.Add(FTP.ProtocolName, InitProtocol(protocolFolderName, new FTP(), new InternalDefaultRunner(FTP.ProtocolName), $"Built-in FTP"));


            // Imported profiles can still contain legacy placeholders, even after upgrading.
            var legacyMacros = new Dictionary<string, string>()
            {
                { "%SSH_PRIVATE_KEY_PATH%", "%1RM_PRIVATE_KEY_PATH%" },
                { "%HOSTNAME%", "%1RM_HOSTNAME%" },
                { "%PORT%", "%1RM_PORT%" },
                { "%USERNAME%", "%1RM_USERNAME%" },
                { "%PASSWORD%", "%1RM_PASSWORD%" },
                { "%PRIVATE_KEY_PATH%", "%1RM_PRIVATE_KEY_PATH%" },
            };

            bool macrosChanged = false;
            string Migrate(string? value)
            {
                if (string.IsNullOrEmpty(value)) return "";
                var migrated = value;
                foreach (var (oldName, currentName) in legacyMacros)
                    migrated = migrated.Replace(oldName, currentName);
                macrosChanged |= migrated != value;
                return migrated;
            }

            foreach (var (protocolName, settings) in ProtocolConfigs)
            {
                foreach (var runner in settings.Runners.OfType<ExternalRunner>())
                {
                    runner.MarcoNames = settings.MarcoNames;
                    runner.OwnerProtocolName = protocolName;
                    runner.Arguments = Migrate(runner.Arguments);
                    // Keep the legacy parameters and the SSH editor's typed value in sync.
                    var parameters = runner.Params ??= new();
                    foreach (var key in parameters.Keys.ToArray())
                        parameters[key] = Migrate(parameters[key]);
                    if (runner is ExternalRunnerForSSH ssh && !string.IsNullOrEmpty(ssh.ArgumentsForPrivateKey))
                        ssh.ArgumentsForPrivateKey = Migrate(ssh.ArgumentsForPrivateKey);
                    foreach (var variable in runner.EnvironmentVariables)
                        if (variable != null) variable.Value = Migrate(variable.Value);
                }
            }
            if (macrosChanged)
            {
                Save();
            }
        }


        public static ProtocolSettings? LoadConfig(string protocolFolderName, string protocolName)
        {
            protocolName = protocolName.ToUpperInvariant();
            var file = Path.Combine(protocolFolderName, $"{protocolName}.json");
            if (File.Exists(file))
            {
                var jsonStr = File.ReadAllText(file, Encoding.UTF8);
                try
                {
                    var c = JsonConvert.DeserializeObject<ProtocolSettings>(jsonStr);
                    if (c != null)
                    {
                        foreach (var runner in c.Runners)
                        {
                            runner.OwnerProtocolName = protocolName;
                        }
                        return c;
                    }
                }
                catch (Exception)
                {
                    // ignored; fall through to the manual parser below, which
                    // tolerates runner entries whose type no longer exists
                    // (e.g. PuttyRunner / KittyRunner after the Rust migration).
                }

                // Recover only registered runners, in file order. InitProtocol will
                // substitute the built-in runner if the selection itself was retired.
                JObject root;
                try
                {
                    root = JObject.Parse(jsonStr);
                }
                catch (JsonException)
                {
                    return null;
                }
                if (root["Runners"] is not JArray runners) return null;

                var recovered = new ProtocolSettings
                {
                    SelectedRunnerName = root["SelectedRunnerName"]?.ToString() ?? ""
                };
                foreach (var item in runners.OfType<JObject>())
                {
                    if (item["$type"]?.ToString() is not { } type ||
                        !Runner.KnownDiscriminators.Contains(type)) continue;
                    try
                    {
                        if (item.ToObject<Runner>() is not { } runner) continue;
                        runner.OwnerProtocolName = protocolName;
                        recovered.Runners.Add(runner);
                    }
                    catch (Exception)
                    {
                        // One malformed runner must not discard its siblings. Its
                        // arguments or environment may contain secrets, so omit them.
                    }
                }
                return recovered.Runners.Count == 0 ? null : recovered;
            }

            return null;
        }

        private static ProtocolSettings InitProtocol<T, T2>(string protocolFolderName, T protocolBase, T2 defaultRunner, string defaultRunnerName) where T : ProtocolBase where T2 : Runner
        {
            var protocolName = protocolBase.Protocol;
            var macros = OtherNameAttributeExtensions.GetOtherNames(protocolBase.GetType()); // get property name for auto complete
            var c = LoadConfig(protocolFolderName, protocolName) ?? new ProtocolSettings();
            c.Init(macros.Select(x => x.Value).ToList(), macros.Select(x => x.Key).ToList());
            if (c.Runners.Count == 0 || c.Runners.All(x => x is InternalDefaultRunner))
            {
                c.Runners ??= new List<Runner>();
                if (VNC.ProtocolName == protocolName)
                {
                    if (c.Runners.All(x => x.Name != "UltraVNC"))
                        c.Runners.Add(new ExternalRunner("UltraVNC", protocolName)
                        {
                            ExePath = @"C:\Program Files (x86)\uvnc\vncviewer.exe",
                            Arguments = @"%1RM_HOSTNAME%:%1RM_PORT% -password %1RM_PASSWORD%",
                            RunWithHosting = false,
                        });
                    if (c.Runners.All(x => x.Name != "TightVNC"))
                        c.Runners.Add(new ExternalRunner("TightVNC", protocolName)
                        {
                            ExePath = @"C:\Program Files\TightVNC\tvnviewer.exe",
                            Arguments = @"%1RM_HOSTNAME%::%1RM_PORT% -password=%1RM_PASSWORD% -scale=auto",
                            RunWithHosting = true,
                            EnvironmentVariables = new ObservableCollection<ExternalRunner.ObservableKvp<string, string>>(new[] { new ExternalRunner.ObservableKvp<string, string>("VNC_PASSWORD", "%1RM_PASSWORD%") }),
                        });
                }
                if (SFTP.ProtocolName == protocolName)
                {
                    if (c.Runners.All(x => x.Name != "WinSCP"))
                        c.Runners.Add(new ExternalRunnerForSSH("WinSCP", protocolName)
                        {
                            ExePath = @"C:\Program Files (x86)\WinSCP\WinSCP.exe",
                            Arguments = @"sftp://%1RM_USERNAME%:%1RM_PASSWORD%@%1RM_HOSTNAME%:%1RM_PORT%",
                            ArgumentsForPrivateKey = @"sftp://%1RM_USERNAME%@%1RM_HOSTNAME%:%1RM_PORT% /privatekey=%1RM_PRIVATE_KEY_PATH%",
                        });
                }
                if (SSH.ProtocolName == protocolName)
                {
                    if (c.Runners.All(x => x.Name != "Windows Terminal"))
                        c.Runners.Add(new ExternalRunnerForSSH("Windows Terminal", protocolName)
                        {
                            ExePath = @"wt.exe",
                            Arguments = @"-w 1 new-tab --title ""%1RM_HOSTNAME%"" --suppressApplicationTitle plink -ssh %1RM_HOSTNAME% -P %1RM_PORT% -%SSH_VERSION% -C -X -no-antispoof -l %1RM_USERNAME% -pw %1RM_PASSWORD%",
                            ArgumentsForPrivateKey = @"-w 1 new-tab --title ""%1RM_HOSTNAME%"" --suppressApplicationTitle plink -ssh %1RM_HOSTNAME% -P %1RM_PORT% -%SSH_VERSION% -C -X -no-antispoof -l %1RM_USERNAME% -i %1RM_PRIVATE_KEY_PATH%",
                        });
                }
            }

            if (c.Runners.FirstOrDefault() is InternalDefaultRunner == false
                || c.Runners.FirstOrDefault()?.Name != defaultRunnerName)
            {
                c.Runners.RemoveAll(x => x is InternalDefaultRunner);
                c.Runners.Insert(0, defaultRunner);
            }

            // 最后赋值，确保无论是从配置加载的还是上面初始化的 InternalDefaultRunner 名称正确
            c.Runners.First(x => x is InternalDefaultRunner).Name = defaultRunnerName;

            // 兼容升级：老配置里 SelectedRunnerName 可能指向已删除的 runner（如 PuTTY/KiTTY），
            // 或指向一个不再存在的 runner。此时回退到默认 runner，避免运行时找不到启动器。
            if (c.Runners.All(x => x.Name != c.SelectedRunnerName))
            {
                c.SelectedRunnerName = defaultRunnerName;
            }
            return c;
        }

        public void Save()
        {
            foreach (var kv in ProtocolConfigs)
            {
                var protocolName = kv.Key;
                var config = kv.Value;
                var file = Path.Combine(AppPathHelper.Instance.ProtocolRunnerDirPath, $"{protocolName}.json");
                RetryHelper.Try(() =>
                {
                    File.WriteAllText(file, JsonConvert.SerializeObject(config, Formatting.Indented), Encoding.UTF8);
                }, actionOnError: exception => UnifyTracing.Error(exception));
            }
        }
    }
}
