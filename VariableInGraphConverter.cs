using System;
using System.Globalization;
using System.Linq;
using Microsoft.Maui.Controls;

namespace HMI_TemperatureControl
{
    public class VariableInGraphConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is PLCGraphGroup graph && parameter is string variableId)
            {
                return graph.VariableIDs.Contains(variableId);
            }
            return false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // Nepotrebujeme spätný smer - stavy meníme ručne v CheckedChanged handleri
            return null;
        }
    }
}
