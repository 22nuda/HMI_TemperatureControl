using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using System;
using System.Collections.ObjectModel;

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
    }
}
