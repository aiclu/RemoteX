using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using _1RM.Service;
using _1RM.Service.DataSource.Model;
using _1RM.Utils;
using _1RM.View.Utils;
using _1RM.View.Utils.MaskAndPop;
using Newtonsoft.Json;
using Shawn.Utils.Wpf;

namespace _1RM.View.Settings.DataSource
{
    public abstract class NetworkSourceSettingViewModel<T> : PopupBase, IDataErrorInfo where T : DataSourceBase, new()
    {
        private readonly T? _original;
        private readonly DataSourceViewModel _parent;
        private readonly Func<T, bool> _test;
        public T New = new();

        private protected NetworkSourceSettingViewModel(DataSourceViewModel parent, T? original, Func<T, bool> test)
        {
            _parent = parent;
            _original = original;
            _test = test;
            Name = original?.DataSourceName ?? "";
            CmdSave = new RelayCommand(_ => Save(), _ => CanSave());
            CmdCancel = new RelayCommand(_ => RequestClose(false));
            CmdTestConnection = new RelayCommand(_ => TestConnection(), _ => IsValidPort);
        }

        protected override void OnClose()
        {
            base.OnClose();
            New.Database_CloseConnection();
        }

        private string _name = "";
        public string Name
        {
            get => _name;
            set => SetAndNotifyIfChanged(ref _name, value ?? "");
        }

        private string _host = "";
        public string Host
        {
            get => _host;
            set => SetAndNotifyIfChanged(ref _host, value ?? "");
        }

        private string _port = "";
        public string Port
        {
            get => _port;
            set => SetAndNotifyIfChanged(ref _port, value ?? "");
        }

        private string _databaseName = "";
        public string DatabaseName
        {
            get => _databaseName;
            set => SetAndNotifyIfChanged(ref _databaseName, value ?? "");
        }

        private string _userName = "";
        public string UserName
        {
            get => _userName;
            set => SetAndNotifyIfChanged(ref _userName, value ?? "");
        }

        private string _password = "";
        public string Password
        {
            get => _password;
            set => SetAndNotifyIfChanged(ref _password, value ?? "");
        }

        public RelayCommand CmdSave { get; }
        public RelayCommand CmdCancel { get; }
        public RelayCommand CmdTestConnection { get; }

        private bool IsValidPort => int.TryParse(Port, out var port) && port is >= 1 and <= 65535;

        public bool CanSave() =>
            this[nameof(Name)] == "" && this[nameof(Host)] == "" && IsValidPort &&
            this[nameof(DatabaseName)] == "" && this[nameof(UserName)] == "" && this[nameof(Password)] == "";

        private protected readonly struct Fields(NetworkSourceSettingViewModel<T> vm, bool trimUser)
        {
            public readonly string Host = vm.Host.Trim();
            public readonly int Port = int.Parse(vm.Port);
            public readonly string Database = vm.DatabaseName.Trim();
            public readonly string UserName = trimUser ? vm.UserName.Trim() : vm.UserName;
            public readonly string Password = vm.Password;
        }

        private protected abstract void SetFields(T source, Fields fields);

        private void Save()
        {
            var target = _original ?? New;
            target.DataSourceName = Name.Trim();
            SetFields(target, new Fields(this, trimUser: true));
            RequestClose(true);
        }

        private void TestConnection()
        {
            // Snapshot the dialog before dispatch. Never modify the live source when testing.
            var name = Name.Trim();
            var fields = new Fields(this, trimUser: false);
            _ = Task.Run(() =>
            {
                MaskLayerController.ShowProcessingRing(assignLayerContainer: this);
                try
                {
                    var target = new T { DataSourceName = name };
                    SetFields(target, fields);
                    var result = _test(target);
                    MessageBoxHelper.Info(IoC.Translate(result ? "Success" : "Failed"), ownerViewModel: this);
                }
                catch (Exception e)
                {
                    MessageBoxHelper.ErrorAlert(e.Message, ownerViewModel: this);
                }
                finally
                {
                    MaskLayerController.HideMask(this);
                }
            });
        }

        [JsonIgnore] public string Error => "";

        [JsonIgnore]
        public string this[string columnName]
        {
            get
            {
                var value = columnName switch
                {
                    nameof(Name) => Name,
                    nameof(Host) => Host,
                    nameof(Port) => Port,
                    nameof(DatabaseName) => DatabaseName,
                    nameof(UserName) => UserName,
                    nameof(Password) => Password,
                    _ => null
                };
                if (value == null) return "";
                if (string.IsNullOrWhiteSpace(value)) return IoC.Translate(LanguageService.CAN_NOT_BE_EMPTY);
                if (columnName == nameof(Port) && !IsValidPort) return "1 - 65535";
                if (columnName == nameof(Name) && _parent.SourceConfigs.Any(x => x != _original &&
                    string.Equals(x.DataSourceName.Trim(), Name.Trim(), StringComparison.CurrentCultureIgnoreCase)))
                    return IoC.Translate(LanguageService.XXX_IS_ALREADY_EXISTED, Name);
                return "";
            }
        }
    }
}
