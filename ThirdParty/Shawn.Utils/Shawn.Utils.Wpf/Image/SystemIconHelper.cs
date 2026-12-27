using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace Shawn.Utils.Wpf.Image
{
    public class SystemIconHelper
    {
        [Flags]
        public enum ShellGetFileInfoFlags : uint
        {
            /// <summary>
            ///     Modify SHGFI_ICON, causing the function to retrieve the file's large icon. The SHGFI_ICON flag must also be set.
            /// </summary>
            LargeIcon = 0x0,

            /// <summary>
            ///     Modify SHGFI_ICON, causing the function to retrieve the file's small icon. Also used to modify SHGFI_SYSICONINDEX,
            ///     causing the function to return the handle to the system image list that contains small icon images. The SHGFI_ICON
            ///     and/or SHGFI_SYSICONINDEX flag must also be set.
            /// </summary>
            SmallIcon = 0x1,

            /// <summary>
            ///     Retrieve the handle to the icon that represents the file and the index of the icon within the system image list.
            ///     The handle is copied to
            ///     the hIcon member of the structure specified by psfi, and the index is copied to the iIcon member.
            /// </summary>
            Icon = 0x100,

            /// <summary>
            ///     Indicates that the function should not attempt to access the file specified by pszPath. Rather, it
            ///     should act as if the file specified by pszPath exists with the file attributes passed in dwFileAttributes.
            ///     This flag cannot be combined with the SHGFI_ATTRIBUTES, SHGFI_EXETYPE, or SHGFI_PIDL flags.
            /// </summary>
            UseFileAttributes = 0x10
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        protected struct SHFILEINFOW
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        };

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        protected static extern IntPtr SHGetFileInfoW(string pszPath, uint dwFileAttributes, ref SHFILEINFOW psfi, uint cbSizeFileInfo, ShellGetFileInfoFlags uFlags);

        /// <summary>
        /// 获得文件或文件夹图标
        /// </summary>
        /// <param name="path">文件类型的扩展名或文件的绝对路径，如".jpg"</param>
        /// <param name="isDir"></param>
        /// <param name="isFile"></param>
        /// <returns></returns>
        public static BitmapSource? GetIcon(string path = "", bool? isDir = null, bool? isFile = null)
        {
            if (isDir != false && Directory.Exists(path))
            {
                return GetThumbnailFromShell(path, ShellGetFileInfoFlags.LargeIcon);
            }

            if (isFile != false && File.Exists(path))
            {
                return GetFileIcon(path);
            }

            // A remote item only needs an association lookup. Never create a local
            // file or folder for a remote name or extension.
            var folder = isDir == true;
            var extension = path == ".*" ? "" : Path.GetExtension(path);
            return ReadShellIcon(folder ? "folder" : "file" + extension,
                ShellGetFileInfoFlags.SmallIcon | ShellGetFileInfoFlags.UseFileAttributes,
                folder ? FileAttributes.Directory : FileAttributes.Normal);
        }

        public static BitmapSource? GetFileIcon(string path)
        {
            if (File.Exists(path))
            {
                using var icon = Icon.ExtractAssociatedIcon(path);
                using var bitmap = icon?.ToBitmap();
                return bitmap?.ToBitmapImage();
            }
            return null;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static BitmapImage? GetThumbnailFromShell(string path, ShellGetFileInfoFlags icon = ShellGetFileInfoFlags.SmallIcon)
            => ReadShellIcon(path, icon, 0);

        private static BitmapImage? ReadShellIcon(string path, ShellGetFileInfoFlags flags, FileAttributes attributes)
        {
            var shinfo = new SHFILEINFOW();
            try
            {
                if (SHGetFileInfoW(path, (uint)attributes, ref shinfo, (uint)Marshal.SizeOf(shinfo),
                        ShellGetFileInfoFlags.Icon | flags) == IntPtr.Zero || shinfo.hIcon == IntPtr.Zero)
                    return null;
                using var icon = Icon.FromHandle(shinfo.hIcon);
                using var thumbnail = icon.ToBitmap();
                return thumbnail.ToBitmapImage();
            }
            catch (Exception e)
            {
                SimpleLogHelper.Fatal(path, e);
                return null;
            }
            finally
            {
                if (shinfo.hIcon != IntPtr.Zero)
                    DestroyIcon(shinfo.hIcon);
            }
        }
    }
}
