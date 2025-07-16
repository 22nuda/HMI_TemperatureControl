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
        public ObservableCollection<TemperatureViewModel> PLCViewModels { get; set; } = new();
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
            PLCViewModels.Clear();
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

            // 🔧 Oprava: prevedieme RegisterList na Registers hneď po načítaní
            foreach (var plc in profile.PLCs)
            {
                foreach (var variable in plc.Variables)
                {
                    variable.Registers = variable.RegisterList
                        .Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => ushort.TryParse(s.Trim(), out var val) ? val : (ushort)0)
                        .ToList();
                }
            }

            for (int i = 0; i < profile.PLCs.Count; i++)
            {
                var plcConfig = profile.PLCs[i];
                var vm = new TemperatureViewModel(plcConfig, i);
                vm.ReferenceWritten += async (s, e) =>
                {
                    await DisplayAlert("Referenčná teplota",
                                       $"Referenčná hodnota {e.Value:0.0} °C pre {vm.Title} bola úspešne zapísaná.",
                                       "OK");
                };
                PLCViewModels.Add(vm);
            }
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            foreach (var vm in PLCViewModels)
            {
                vm.Dispose();
            }
        }

        private async void OnProfilesClicked(object sender, EventArgs e)
        {
            await Shell.Current.GoToAsync("//ProfilePage");
        }

        // 🔧 Odstránenie konkrétnej veličiny z PLC + uloženie profilu
        private void OnRemoveVariableClicked(object sender, EventArgs e)
        {
            if (sender is Button btn && btn.BindingContext is PLCVariable variable)
            {
                foreach (var plc in ProfileManager.Profiles.SelectMany(p => p.PLCs))
                {
                    if (plc.Variables.Contains(variable))
                    {
                        plc.Variables.Remove(variable);
                        break;
                    }
                }
                ProfileManager.SaveProfiles();
            }
        }
    }
}
