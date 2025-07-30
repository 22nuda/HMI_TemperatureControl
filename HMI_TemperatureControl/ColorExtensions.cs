using Microsoft.Maui.Graphics;
using SkiaSharp;

namespace HMI_TemperatureControl
{
    public static class ColorExtensions
    {
        public static Color ToMauiColor(this SKColor skColor)
        {
            return Color.FromRgba(skColor.Red, skColor.Green, skColor.Blue, skColor.Alpha);
        }
    }
}