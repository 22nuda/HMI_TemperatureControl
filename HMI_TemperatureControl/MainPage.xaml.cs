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

            // 🔧 Spracovanie každej veličiny: registre + ID
            foreach (var plc in profile.PLCs)
            {
                foreach (var variable in plc.Variables)
                {
                    // Registre
                    variable.Registers = variable.RegisterList
                        .Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => ushort.TryParse(s.Trim(), out var val) ? val : (ushort)0)
                        .ToList();

                    // Ak ID nie je vyplnené, vygeneruj ho
                    if (string.IsNullOrWhiteSpace(variable.ID))
                    {
                        variable.ID = variable.Name.Replace(" ", "_") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                    }
                }
            }

            // Vytvorenie ViewModelov
            for (int i = 0; i < profile.PLCs.Count; i++)
            {
                var plcConfig = profile.PLCs[i];
                var vm = new TemperatureViewModel(plcConfig, i);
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
