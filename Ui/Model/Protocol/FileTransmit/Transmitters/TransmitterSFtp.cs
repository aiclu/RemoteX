using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using _1RM.Service.RustFtp;

namespace _1RM.Model.Protocol.FileTransmit.Transmitters
{
    /// <summary>
    /// SFTP transmitter backed by the in-process Rust core (russh-sftp via FFI).
    /// Replaces the SSH.NET implementation.
    /// </summary>
    public class TransmitterSFtp : ITransmitter
    {
        public readonly string Hostname;
        public readonly int Port;
        public readonly string Username;
        public readonly string Password;
        public readonly string SshKeyPath;
        private readonly TransferConnection<RustFtpBridge> _connection;

        public TransmitterSFtp(string host, int port, string username, string key, bool keyIsPassword)
        {
            Hostname = host;
            Port = port;
            Username = username;
            if (keyIsPassword)
            {
                Password = key;
                SshKeyPath = "";
            }
            else
            {
                Password = "";
                SshKeyPath = key;
            }
            _connection = new TransferConnection<RustFtpBridge>(Task.Run(() =>
                RustFtpBridge.ConnectSftp(host, (ushort)port, username,
                    string.IsNullOrWhiteSpace(Password) ? null : Password,
                    string.IsNullOrWhiteSpace(SshKeyPath) ? null : SshKeyPath)));
        }

        ~TransmitterSFtp()
        {
            Release();
        }

        public async Task Conn()
        {
            await _connection.GetAsync();
        }

        public bool IsConnected()
        {
            return _connection.IsConnected;
        }

        public ITransmitter Clone()
        {
            if (!string.IsNullOrWhiteSpace(Password))
                return new TransmitterSFtp(Hostname, Port, Username, Password, true);
            else
                return new TransmitterSFtp(Hostname, Port, Username, SshKeyPath, false);
        }

        public async Task<RemoteItem?> Get(string path)
        {
            var session = await _connection.GetAsync();
            if (session == null) return null;
            return await Exists(path) ? (await ListDirectoryItems(GetParentPath(path)))
                .FirstOrDefault(x => string.Equals(x.FullName, path, StringComparison.OrdinalIgnoreCase)) : null;
        }

        private static string GetParentPath(string path)
        {
            var idx = path.LastIndexOf("/", StringComparison.Ordinal);
            return idx <= 0 ? "/" : path.Substring(0, idx);
        }

        public async Task<List<RemoteItem>> ListDirectoryItems(string path)
        {
            var session = await _connection.GetAsync();
            if (session == null) return new List<RemoteItem>();
            var items = session.ListDirectoryItems(path);
            foreach (var item in items)
            {
                if (item.IsDirectory)
                {
                    item.Icon = TransmitItemIconCache.GetDictIcon();
                    item.FileType = "folder";
                    if (item.IsSymlink)
                        item.Icon = TransmitItemIconCache.GetDictIcon(Environment.GetFolderPath(Environment.SpecialFolder.Favorites));
                }
                else
                {
                    if (item.IsSymlink)
                        item.FileType = ".lnk";
                    if (item.Name.IndexOf(".", StringComparison.Ordinal) > 0)
                    {
                        var ext = item.Name.Substring(item.Name.LastIndexOf(".", StringComparison.Ordinal)).ToLower();
                        item.FileType = ext;
                        item.Icon = TransmitItemIconCache.GetFileIcon(ext);
                    }
                    else
                    {
                        item.Icon = TransmitItemIconCache.GetFileIcon();
                    }
                }
            }
            return items;
        }

        public async Task<bool> Exists(string path)
        {
            var session = await _connection.GetAsync();
            if (session == null) return false;
            try
            {
                return session.Exists(path);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task Delete(string path)
        {
            var session = await _connection.GetAsync();
            if (session == null) return;
            var item = await Get(path);
            if (item == null) return;
            session.Delete(item.FullName);
        }

        public async Task Delete(RemoteItem item)
        {
            await Delete(item.FullName);
        }

        public async Task CreateDirectory(string path)
        {
            var session = await _connection.GetAsync();
            if (session == null) return;
            try
            {
                if (!session.Exists(path))
                    session.CreateDirectory(path);
            }
            catch (Exception)
            {
                // ignored: directory may already exist
            }
        }

        public async Task RenameFile(string path, string newPath)
        {
            var session = await _connection.GetAsync();
            if (session == null || path == newPath) return;
            if (await Exists(path))
                session.RenameFile(path, newPath);
        }

        public async Task UploadFile(string localFilePath, string saveToRemotePath, Action<ulong> writeCallBack, CancellationToken cancellationToken)
        {
            var fi = new FileInfo(localFilePath);
            if (fi?.Exists != true)
                return;

            var session = await _connection.GetAsync();
            if (session == null) return;
            await session.UploadFileAsync(localFilePath, saveToRemotePath, writeCallBack, cancellationToken);
        }

        public async Task DownloadFile(string remoteFilePath, string saveToLocalPath, Action<ulong> readCallBack, CancellationToken cancellationToken)
        {
            var session = await _connection.GetAsync();
            if (session == null) return;
            await session.DownloadFileAsync(remoteFilePath, saveToLocalPath, readCallBack, cancellationToken);
        }

        public void Release()
        {
            _ = _connection?.ReleaseAsync();
            GC.SuppressFinalize(this);
        }
    }
}
