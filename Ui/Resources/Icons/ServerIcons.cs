using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Shawn.Utils.Wpf.Image;
using Shawn.Utils.Wpf.Native;

namespace _1RM.Resources.Icons
{
    public class ServerIcons
    {
        #region singleton

        private static ServerIcons? _uniqueInstance;
        public static ServerIcons Instance
        {
            get
            {
                _uniqueInstance ??= new ServerIcons();
                return _uniqueInstance;
            }
        }

        public static void Init()
        {
            _uniqueInstance = new ServerIcons();
        }

        #endregion singleton

        private ServerIcons()
        {
            Task.Factory.StartNew(() =>
            {
                var resourceName = this.GetType().Assembly.GetName().Name + ".g";
                var mgr = new ResourceManager(resourceName, this.GetType().Assembly);
                using var set = mgr.GetResourceSet(CultureInfo.CurrentCulture, true, true);
                if (set == null) return;

                var keys = new List<string>();
                foreach (DictionaryEntry each in set)
                {
                    var key = each.Key.ToString()!;
                    if (key.Contains("resources/icons/", StringComparison.OrdinalIgnoreCase)
                        && key.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        keys.Add(key);
                    }
                }
                var keyArray = keys.ToArray();
                Array.Sort(keyArray, NaturalCmpLogicalW.Get());
                foreach (var key in keyArray)
                {
                    using var s = (UnmanagedMemoryStream)set.GetObject(key, true)!;
                    var img = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    using var bm = img.ToBitmap();
                    IconsBase64.Add(bm.ToBitmapSource().ToBase64());
                }
            });
        }

        public List<string> IconsBase64 { get; set; } = new List<string>();

        public List<BitmapSource>? _icons;
        public List<BitmapSource> Icons
        {
            get
            {
                _icons ??= IconsBase64.Select(x =>
                {
                    using var bitmap = Convert.FromBase64String(x).BitmapFromBytes();
                    return bitmap.ToBitmapSource();
                }).ToList();
                return _icons;
            }
        }
    }
}
