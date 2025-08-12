using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace HMI_TemperatureControl
{
    [QueryProperty(nameof(ProfileName), "profile")]
    public partial class MainPage : ContentPage
    {
        public ObservableCollection<ObservableVariableViewModel> Variables { get; set; } = new();
        private string profileName = string.Empty;

        public MainPage()
        {
            InitializeComponent();
            BindingContext = this;
        }

        public string ProfileName
        {
            get => profileName;
            set
            {
                profileName = value;
                if (!string.IsNullOrEmpty(profileName))
                {
                    LoadProfile(profileName);
                }
            }
        }

        private void LoadProfile(string name)
        {
            Variables.Clear();

            var profile = ProfileManager.GetProfile(name);
            if (profile == null)
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    await DisplayAlert("Profil nenájdený", $"Profil \"{name}\" neexistuje.", "OK");
                    await Shell.Current.GoToAsync("//ProfilePage");
                });
                return;
            }

            foreach (var plc in profile.PLCs)
            {
                foreach (var variable in plc.Variables)
                {
                    variable.Registers = variable.RegisterList
                        .Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => ushort.TryParse(s.Trim(), out var val) ? val : (ushort)0)
                        .ToList();

                    if (string.IsNullOrWhiteSpace(variable.ID))
                    {
                        variable.ID = variable.Name.Replace(" ", "_") + "_" + Guid.NewGuid().ToString("N")[..6];
                    }

                    var vm = new ObservableVariableViewModel(variable);
                    Variables.Add(vm);
                }
            }
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            DataCacheService.ValueChanged += OnDataCacheValueChanged;
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            DataCacheService.ValueChanged -= OnDataCacheValueChanged;
        }

        private void OnDataCacheValueChanged(string variableId, float value, DateTime timestamp)
        {
            var vm = Variables.FirstOrDefault(v => v.Variable.ID == variableId);
            if (vm != null)
            {
                vm.Value = value;
                vm.Timestamp = timestamp;
            }
        }

        private async void OnProfilesClicked(object sender, EventArgs e)
        {
            await Shell.Current.GoToAsync("//ProfilePage");
        }

        private async void OnHMIClicked(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(profileName))
            {
                await Shell.Current.GoToAsync($"//HMIPage?profile={Uri.EscapeDataString(profileName)}");
            }
            else
            {
                await DisplayAlert("Chyba", "Nie je načítaný žiadny profil.", "OK");
            }
        }
    }

    public class ObservableVariableViewModel : BindableObject
    {
        public PLCVariable Variable { get; }
        private float _value;
        private DateTime _timestamp;

        public ObservableVariableViewModel(PLCVariable variable)
        {
            Variable = variable;
        }

        public float Value
        {
            get => _value;
            set
            {
                _value = value;
                OnPropertyChanged();
            }
        }

        public DateTime Timestamp
        {
            get => _timestamp;
            set
            {
                _timestamp = value;
                OnPropertyChanged();
            }
        }
    }
}
