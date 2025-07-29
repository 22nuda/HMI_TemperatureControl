using System;
using System.Collections;
using System.Globalization;
using Microsoft.Maui.Controls;

namespace HMI_TemperatureControl
{
    // Value converter: returns true if a collection (or count) has more than one element (used to enable/disable remove buttons)
    public class GreaterThanOneConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is ICollection col)
            {
                return col.Count > 1;
            }
            if (value is int i)
            {
                return i > 1;
            }
            return false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
