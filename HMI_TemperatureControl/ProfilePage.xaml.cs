using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
using System;
using System.Collections.ObjectModel;

namespace HMI_TemperatureControl
{
    public partial class ProfilePage : ContentPage
    {
        public ObservableCollection<Profile> Profiles { get; set; } = new();
        private Profile? selectedProfile;
        private Profile? currentEditingProfile;

        public ProfilePage()
        {
            InitializeComponent();
            BindingContext = this;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            Profiles.Clear();
            foreach (var profile in ProfileManager.Profiles)
            {
                Profiles.Add(profile);
            }
            ProfilesCollection.SelectedItem = null;
            selectedProfile = null;
            EditButton.IsEnabled = false;
            DeleteButton.IsEnabled = false;
            LoadButton.IsEnabled = false;
        }

        private void OnProfileSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.Count > 0)
                selectedProfile = e.CurrentSelection[0] as Profile;
            else
                selectedProfile = null;
            EditButton.IsEnabled = selectedProfile != null;
            DeleteButton.IsEnabled = selectedProfile != null;
            LoadButton.IsEnabled = selectedProfile != null;
        }

        private void OnAddProfileClicked(object sender, EventArgs e)
        {
            var newProfile = new Profile { Name = "Nov˝ profil" };
            newProfile.PLCs.Add(new PLCConfig { Port = 502, ID = 1 });
            selectedProfile = null;
            StartEditingProfile(newProfile);
        }

        private void OnEditProfileClicked(object sender, EventArgs e)
        {
            if (selectedProfile == null) return;
            var profileCopy = new Profile { Name = selectedProfile.Name };
            foreach (var plc in selectedProfile.PLCs)
            {
                var plcCopy = new PLCConfig
                {
                    Name = plc.Name,
                    IP = plc.IP,
                    Port = plc.Port,
                    ID = plc.ID
                };
                plcCopy.Addresses.AddRange(plc.Addresses);
                plcCopy.AddressList = string.Join(",", plcCopy.Addresses);
                profileCopy.PLCs.Add(plcCopy);
            }
            StartEditingProfile(profileCopy);
        }

        private void StartEditingProfile(Profile profile)
        {
            currentEditingProfile = profile;
            EditSection.BindingContext = currentEditingProfile;
            foreach (var plc in currentEditingProfile.PLCs)
            {
                if (plc.Addresses.Count > 0 && string.IsNullOrEmpty(plc.AddressList))
                {
                    plc.AddressList = string.Join(",", plc.Addresses);
                }
            }
            ProfilesCollection.IsVisible = false;
            AddButton.IsVisible = false;
            EditButton.IsVisible = false;
            DeleteButton.IsVisible = false;
            LoadButton.IsVisible = false;
            EditSection.IsVisible = true;
        }

        private void OnAddPLCClicked(object sender, EventArgs e)
        {
            if (currentEditingProfile == null) return;
            currentEditingProfile.PLCs.Add(new PLCConfig { Port = 502, ID = 1 });
        }

        private void OnRemovePLCClicked(object sender, EventArgs e)
        {
            if (currentEditingProfile == null) return;
            if (sender is Button btn && btn.BindingContext is PLCConfig plc)
            {
                if (currentEditingProfile.PLCs.Contains(plc) && currentEditingProfile.PLCs.Count > 1)
                {
                    currentEditingProfile.PLCs.Remove(plc);
                }
            }
        }

        private async void OnSaveProfileClicked(object sender, EventArgs e)
        {
            if (currentEditingProfile == null) return;
            foreach (var plc in currentEditingProfile.PLCs)
            {
                plc.Addresses.Clear();
                if (!string.IsNullOrWhiteSpace(plc.AddressList))
                {
                    string[] parts = plc.AddressList.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var part in parts)
                    {
                        if (ushort.TryParse(part, out ushort addr))
                        {
                            plc.Addresses.Add(addr);
                        }
                    }
                }
                if (plc.Addresses.Count == 0)
                {
                    plc.Addresses.Add(0);
                    plc.Addresses.Add(100);
                }
            }
            if (selectedProfile == null)
            {
                ProfileManager.Profiles.Add(currentEditingProfile);
                Profiles.Add(currentEditingProfile);
            }
            else
            {
                int index = ProfileManager.Profiles.IndexOf(selectedProfile);
                if (index >= 0)
                    ProfileManager.Profiles[index] = currentEditingProfile;
                else
                    ProfileManager.Profiles.Add(currentEditingProfile);
                int uiIndex = Profiles.IndexOf(selectedProfile);
                if (uiIndex >= 0)
                    Profiles[uiIndex] = currentEditingProfile;
                else
                    Profiles.Add(currentEditingProfile);
            }
            ProfileManager.SaveProfiles();
            EndEditing();
        }

        private void OnCancelEditClicked(object sender, EventArgs e)
        {
            EndEditing();
        }

        private void EndEditing()
        {
            currentEditingProfile = null;
            EditSection.IsVisible = false;
            ProfilesCollection.IsVisible = true;
            AddButton.IsVisible = true;
            EditButton.IsVisible = true;
            DeleteButton.IsVisible = true;
            LoadButton.IsVisible = true;
            ProfilesCollection.SelectedItem = null;
            selectedProfile = null;
            EditButton.IsEnabled = false;
            DeleteButton.IsEnabled = false;
            LoadButton.IsEnabled = false;
        }

        private async void OnDeleteProfileClicked(object sender, EventArgs e)
        {
            if (selectedProfile == null) return;
            bool confirm = await DisplayAlert("Potvrdiù zmazanie",
                                             $"Naozaj si prajete zmazaù profil '{selectedProfile.Name}'?",
                                             "¡no", "Nie");
            if (!confirm) return;

            // UloûÌme n·zov pred zmazanÌm
            string profileNameToDelete = selectedProfile?.Name ?? string.Empty;



            // Remove profile from both lists
            ProfileManager.Profiles.Remove(selectedProfile);
            if (Profiles.Contains(selectedProfile))
                Profiles.Remove(selectedProfile);

            // Clear saved preference if needed
            string lastName = Preferences.Default.Get("LastProfileName", string.Empty);
            if (profileNameToDelete == lastName)
            {
                Preferences.Default.Remove("LastProfileName");
            }
            selectedProfile = null;
        }

        private async void OnLoadProfileClicked(object sender, EventArgs e)
        {
            if (selectedProfile == null) return;
            Preferences.Default.Set("LastProfileName", selectedProfile.Name);
            await Shell.Current.GoToAsync($"//MainPage?profile={Uri.EscapeDataString(selectedProfile.Name)}");
        }
    }
}
