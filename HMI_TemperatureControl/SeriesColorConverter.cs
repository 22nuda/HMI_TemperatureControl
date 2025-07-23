using LiveChartsCore.Kernel.Drawing;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Maui.Controls;
using SkiaSharp;
using System;
using System.Globalization;

namespace HMI_TemperatureControl
{
    public class SeriesColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is SolidColorPaint paint && paint.Color is SKColor skColor)
            {
                return Color.FromRgba(skColor.Red, skColor.Green, skColor.Blue, skColor.Alpha);
            }

            return Colors.Transparent;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotImplementedException();
    }
}
