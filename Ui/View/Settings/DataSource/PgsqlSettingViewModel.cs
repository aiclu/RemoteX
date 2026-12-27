using _1RM.Service.DataSource.Model;

namespace _1RM.View.Settings.DataSource
{
    public class PgsqlSettingViewModel : NetworkSourceSettingViewModel<PgsqlSource>
    {
        public PgsqlSettingViewModel(DataSourceViewModel dataSourceViewModel, PgsqlSource? pgsqlConfig = null)
            : base(dataSourceViewModel, pgsqlConfig, PgsqlSource.TestConnection)
        {
            var source = pgsqlConfig ?? New;
            Host = source.Host;
            Port = source.Port.ToString();
            DatabaseName = source.DatabaseName;
            UserName = source.UserName;
            Password = source.Password;
        }

        private protected override void SetFields(PgsqlSource source, Fields fields)
        {
            source.Host = fields.Host;
            source.Port = fields.Port;
            source.DatabaseName = fields.Database;
            source.UserName = fields.UserName;
            source.Password = fields.Password;
        }
    }
}
