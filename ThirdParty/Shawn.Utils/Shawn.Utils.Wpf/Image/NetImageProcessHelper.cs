using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

# nullable disable
namespace Shawn.Utils.Wpf.Image
{
    public static class NetImageProcessHelper
    {
        public static Bitmap ToBitmap<T>(this T source) where T : BitmapSource
        {
            var bmp = new Bitmap(source.PixelWidth, source.PixelHeight, PixelFormat.Format32bppPArgb);
            var data = bmp.LockBits(new Rectangle(System.Drawing.Point.Empty, bmp.Size),
                ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                source.CopyPixels(Int32Rect.Empty, data.Scan0, data.Height * data.Stride, data.Stride);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return bmp;
        }

        public static Bitmap BitmapFromBytes(this byte[] bytes)
        {
            try
            {
                var ms = new MemoryStream(bytes);
                var ret = new Bitmap(ms);
                return ret;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static byte[] ToBytes(this Bitmap bitmap)
        {
            using var ms = new MemoryStream();
            bitmap.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }

        public static byte[] ToBytes<T>(this T source) where T : BitmapSource
        {
            using var bitmap = source?.ToBitmap();
            return bitmap?.ToBytes() ?? Array.Empty<byte>();
        }

        public static string ToBase64<T>(this T source) where T : BitmapSource
        {
            return Convert.ToBase64String(source.ToBytes());
        }

        public static BitmapImage ToBitmapImage(this Bitmap src)
        {
            using var ms = new MemoryStream();
            src.Save(ms, ImageFormat.Png);
            ms.Seek(0, SeekOrigin.Begin);
            BitmapImage bitmapImage = new BitmapImage();
            bitmapImage.BeginInit();
            // According to MSDN, "The default OnDemand cache option retains access to the stream until the image is needed."
            // Force the bitmap to load right now so we can dispose the stream.
            bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
            bitmapImage.StreamSource = ms;
            bitmapImage.EndInit();
            bitmapImage.Freeze();
            return bitmapImage;
        }

        // Convert a Bitmap to a BitmapSource.
        public static BitmapSource ToBitmapSource(this Bitmap src)
        {
            if (src == null)
                return null;
            var ptr = src.GetHbitmap(); //obtain the Hbitmap
            try
            {
                var bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                    ptr,
                    IntPtr.Zero,
                    Int32Rect.Empty,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                return bs;
            }
            finally
            {
                DeleteObject(ptr); //release the HBitmap
            }
        }

        public static Bitmap ReadImgFile(string filePath)
        {
            try
            {
                using var stream = File.OpenRead(filePath);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = stream;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                return ToBitmap(bitmap);
            }
            catch (Exception)
            {
                return null;
            }
        }

        [DllImport("gdi32")]
        private static extern int DeleteObject(IntPtr o);
    }
}
