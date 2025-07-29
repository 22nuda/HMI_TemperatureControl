using System;
using System.Globalization;
using System.Linq;
using Microsoft.Maui.Controls;

namespace HMI_TemperatureControl
{
    public class VariableInGraphConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length == 2 && values[0] is PLCGraphGroup graph && values[1] is PLCVariable variable)
            {
                return graph.VariableIDs.Contains(variable.ID);
            }
            return false;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            // Pre MultiValueConverter nie je možné spoľahlivo rekonštruovať pôvodné objekty
            // z boolean hodnoty. Vrátime DoNothing aby sa zabránilo chybám.
            return [Binding.DoNothing, Binding.DoNothing];
        }
    }
}
