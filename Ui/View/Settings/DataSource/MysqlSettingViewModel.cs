using _1RM.Service.DataSource.Model;

namespace _1RM.View.Settings.DataSource
{
    public class MysqlSettingViewModel : NetworkSourceSettingViewModel<MysqlSource>
    {
        public MysqlSettingViewModel(DataSourceViewModel dataSourceViewModel, MysqlSource? mysqlConfig = null)
            : base(dataSourceViewModel, mysqlConfig, MysqlSource.TestConnection)
        {
            var source = mysqlConfig ?? New;
            Host = source.Host;
            Port = source.Port.ToString();
            DatabaseName = source.DatabaseName;
            UserName = source.UserName;
            Password = source.Password;
        }

        private protected override void SetFields(MysqlSource source, Fields fields)
        {
            source.Host = fields.Host;
            source.Port = fields.Port;
            source.DatabaseName = fields.Database;
            source.UserName = fields.UserName;
            source.Password = fields.Password;
        }
    }
}
