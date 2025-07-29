using System;
using System.Collections.ObjectModel;

namespace HMI_TemperatureControl
{
    // Configuration for a profile containing multiple PLCs
    public class Profile
    {
        public string Name { get; set; } = string.Empty;
        public ObservableCollection<PLCConfig> PLCs { get; set; } = new();
    }
}
