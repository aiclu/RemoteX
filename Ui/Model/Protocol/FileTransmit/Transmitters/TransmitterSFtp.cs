using System.Threading.Tasks;
using _1RM.Service.RustFtp;

namespace _1RM.Model.Protocol.FileTransmit.Transmitters
{
    public class TransmitterSFtp : TransmitterBase
    {
        public readonly string Hostname;
        public readonly int Port;
        public readonly string Username;
        public readonly string Password;
        public readonly string SshKeyPath;

        public TransmitterSFtp(string host, int port, string username, string key, bool keyIsPassword)
            : base(Task.Run(() => RustFtpBridge.ConnectSftp(host, (ushort)port, username,
                keyIsPassword && !string.IsNullOrWhiteSpace(key) ? key : null,
                !keyIsPassword && !string.IsNullOrWhiteSpace(key) ? key : null)))
        {
            Hostname = host;
            Port = port;
            Username = username;
            Password = keyIsPassword ? key : "";
            SshKeyPath = keyIsPassword ? "" : key;
        }

        public override ITransmitter Clone() => !string.IsNullOrWhiteSpace(Password)
            ? new TransmitterSFtp(Hostname, Port, Username, Password, true)
            : new TransmitterSFtp(Hostname, Port, Username, SshKeyPath, false);
    }
}
