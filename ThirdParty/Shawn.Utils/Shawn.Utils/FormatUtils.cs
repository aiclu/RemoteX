using System;

namespace Shawn.Utils
{
    public static class FormatUtils
    {
        private static readonly string[] sizes = { "B", "KiB", "MiB", "GiB" };

        public static string BytesToHuman(double bytes, int decimalPlaces = 0)
        {
            // http://stackoverflow.com/a/281679/1086121
            int order = 0;
            while (bytes >= 1024 && order + 1 < sizes.Length)
            {
                order++;
                bytes = bytes / 1024;
            }
            var placesFmtString = (order > 0) ? new String('0', decimalPlaces) : String.Empty;
            return String.Format("{0:0." + placesFmtString + "}{1}", bytes, sizes[order]);
        }
    }
}