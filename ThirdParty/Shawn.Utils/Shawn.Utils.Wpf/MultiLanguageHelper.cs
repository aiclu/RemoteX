using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Markup;

namespace Shawn.Utils.Wpf
{
    public static class MultiLanguageHelper
    {
        /// <summary>
        /// get lang file path by this key: VarResourceDictionary[MultiLanguageHelper.LangFilePathKey]
        /// to determine which lang it is
        /// </summary>
        public const string LangFilePathKey = "__Lang_File_Path_Key";

        /// <summary>
        /// to determine which lang it is
        /// </summary>
        public const string ResourceTypeKey = "__Resource_Type_Key";

        public const string ResourceTypeValue = "__Resource_Type_Value=languages";

        private static void SetKey(IDictionary rd, string key, string value)
        {
            if (!rd.Contains(key))
                rd.Add(key, value);
            else
                rd[key] = value;
        }

        public static ResourceDictionary? LangDictFromXamlFile(string path)
        {
            Debug.Assert(path.ToLower().EndsWith(".xaml"));
            var fi = new FileInfo(path);
            if (fi?.Exists != true) return null;
            using var fs = new FileStream(fi.FullName, FileMode.Open);
            if (XamlReader.Load(fs) is ResourceDictionary rd)
            {
                SetKey(rd, LangFilePathKey, fi.FullName);
                SetKey(rd, ResourceTypeKey, ResourceTypeValue);
                return rd;
            }
            return null;
        }

        public static ResourceDictionary? LangDictFromXamlUri(Uri uri)
        {
            try
            {
                var rd = new ResourceDictionary()
                {
                    Source = uri
                };
                SetKey(rd, LangFilePathKey, uri.AbsolutePath);
                SetKey(rd, ResourceTypeKey, ResourceTypeValue);
                return rd;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void ChangeLanguage(this ResourceDictionary resources, ResourceDictionary lang)
        {
            Debug.Assert(resources != null);
            Debug.Assert(lang != null);
            if (resources != null && lang != null)
            {
                var rs1 = resources.MergedDictionaries.Where(o => o.Source != null && o.Source.IsAbsoluteUri && o.Source.AbsolutePath.ToLower().IndexOf("Languages/".ToLower(), StringComparison.Ordinal) >= 0).ToArray();
                foreach (var r in rs1)
                {
                    resources.MergedDictionaries.Remove(r);
                }

                var rs2 = resources.MergedDictionaries.Where(o => o.Contains(ResourceTypeKey) && o[ResourceTypeKey].ToString() == ResourceTypeValue).ToArray();
                foreach (var r in rs2)
                {
                    resources.MergedDictionaries.Remove(r);
                }

                resources.MergedDictionaries.Add(lang);
            }
        }

        public static List<string> FindMissingFields(ResourceDictionary baseResourceDictionary, ResourceDictionary? resource)
        {
            Debug.Assert(baseResourceDictionary != null);
            Debug.Assert(resource != null);
            var missingFields = new List<string>();
            if (baseResourceDictionary != null)
                foreach (DictionaryEntry entry in baseResourceDictionary)
                {
                    if (resource?.Contains(entry.Key) != true && entry.Key is string key)
                    {
                        missingFields.Add(key);
                    }
                }

            return missingFields;
        }
    }
}