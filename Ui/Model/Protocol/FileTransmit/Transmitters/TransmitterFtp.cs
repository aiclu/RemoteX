using System.Threading.Tasks;
using _1RM.Service.RustFtp;

namespace _1RM.Model.Protocol.FileTransmit.Transmitters
{
    public class TransmitterFtp : TransmitterBase
    {
        public readonly string Hostname;
        public readonly int Port;
        public readonly string Username;
        public readonly string Password;

        public TransmitterFtp(string host, int port, string username, string password)
            : base(Task.Run(() => RustFtpBridge.ConnectFtp(host, (ushort)port, username, password)))
        {
            Hostname = host;
            Port = port;
            Username = username;
            Password = password;
        }

        public override ITransmitter Clone() => new TransmitterFtp(Hostname, Port, Username, Password);
    }
}
