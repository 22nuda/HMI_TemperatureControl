using System.ComponentModel;
using Microsoft.Maui.Graphics;

namespace HMI_TemperatureControl.Models
{
    public class DisplayVariable : INotifyPropertyChanged
    {
        private float _currentValue;
        private Color _valueColor = Colors.White;

        public string VariableID { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        
        public float CurrentValue
        {
            get => _currentValue;
            set { _currentValue = value; OnPropertyChanged(); OnPropertyChanged(nameof(FormattedValue)); }
        }

        public Color ValueColor
        {
            get => _valueColor;
            set { _valueColor = value; OnPropertyChanged(); }
        }

        public double X { get; set; }
        public double Y { get; set; }
        public double Scale { get; set; } = 1.0;

        public string FormattedValue => $"{_currentValue:F1}";
        public Rect LayoutBounds => new(X, Y, 120, 80); // Fixed size instead of AutoSize

        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}