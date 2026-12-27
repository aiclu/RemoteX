using System;
using Color = System.Windows.Media.Color;

namespace ColorPickerWPF.Code
{
    internal static class Util
    {
        public static string ToHexString(this Color c)
        {
            return "#" + c.A.ToString("X2") + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        public static float GetHue(this System.Windows.Media.Color c)
        {
            var color = System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);
            return color.GetHue();
        }

        public static float GetBrightness(this System.Windows.Media.Color c)
        {
            var color = System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);
            return color.GetBrightness();
        }

        public static float GetSaturation(this System.Windows.Media.Color c)
        {
            var color = System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);
            return color.GetSaturation();
        }

        public static Color FromAhsb(int alpha, float hue, float saturation, float brightness)
        {

            if (0 > alpha || 255 < alpha)
            {
                throw new ArgumentOutOfRangeException("alpha", alpha,
                  "Value must be within a range of 0 - 255.");
            }
            if (0f > hue || 360f < hue)
            {
                throw new ArgumentOutOfRangeException("hue", hue,
                  "Value must be within a range of 0 - 360.");
            }
            if (0f > saturation || 1f < saturation)
            {
                throw new ArgumentOutOfRangeException("saturation", saturation,
                  "Value must be within a range of 0 - 1.");
            }
            if (0f > brightness || 1f < brightness)
            {
                throw new ArgumentOutOfRangeException("brightness", brightness,
                  "Value must be within a range of 0 - 1.");
            }

            if (0 == saturation)
            {
                return Color.FromArgb((byte)alpha, Convert.ToByte(brightness * 255),
                  Convert.ToByte(brightness * 255), Convert.ToByte(brightness * 255));
            }

            float fMax, fMid, fMin;
            int iSextant;
            byte iMax, iMid, iMin;

            if (0.5 < brightness)
            {
                fMax = brightness - (brightness * saturation) + saturation;
                fMin = brightness + (brightness * saturation) - saturation;
            }
            else
            {
                fMax = brightness + (brightness * saturation);
                fMin = brightness - (brightness * saturation);
            }

            iSextant = (int)Math.Floor(hue / 60f);
            if (300f <= hue)
            {
                hue -= 360f;
            }
            hue /= 60f;
            hue -= 2f * (float)Math.Floor(((iSextant + 1f) % 6f) / 2f);
            if (0 == iSextant % 2)
            {
                fMid = hue * (fMax - fMin) + fMin;
            }
            else
            {
                fMid = fMin - hue * (fMax - fMin);
            }

            iMax = Convert.ToByte(fMax * 255);
            iMid = Convert.ToByte(fMid * 255);
            iMin = Convert.ToByte(fMin * 255);

            switch (iSextant)
            {
                case 1:
                    return Color.FromArgb((byte)alpha, iMid, iMax, iMin);
                case 2:
                    return Color.FromArgb((byte)alpha, iMin, iMax, iMid);
                case 3:
                    return Color.FromArgb((byte)alpha, iMin, iMid, iMax);
                case 4:
                    return Color.FromArgb((byte)alpha, iMid, iMin, iMax);
                case 5:
                    return Color.FromArgb((byte)alpha, iMax, iMin, iMid);
                default:
                    return Color.FromArgb((byte)alpha, iMax, iMid, iMin);
            }
        }
    }
}
