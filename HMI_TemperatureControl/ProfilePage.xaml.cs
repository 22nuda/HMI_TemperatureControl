using System.IO;        // Pre File.Create, File.WriteAllTextAsync, atď.
using System.Text;      // Pre Encoding.UTF8
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Concurrent;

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
            UpdateButtonStates();
        }

        // ✅ OPRAVENÉ - lepšie handling pre Android
        private void OnProfileSelected(object sender, SelectionChangedEventArgs e)
        {
            selectedProfile = e.CurrentSelection.FirstOrDefault() as Profile;
            UpdateButtonStates();
        }

        // ✅ NOVÁ METÓDA - alternatívny handler pre tap gesture
        private void OnProfileTapped(object sender, EventArgs e)
        {
            if (sender is Border border && border.BindingContext is Profile profile)
            {
                selectedProfile = profile;
                ProfilesCollection.SelectedItem = profile;
                UpdateButtonStates();
            }
        }

        // ✅ NOVÁ METÓDA - centralizovaná správa stavov tlačidiel
        private void UpdateButtonStates()
        {
            bool hasSelection = selectedProfile != null;
            EditButton.IsEnabled = hasSelection;
            DeleteButton.IsEnabled = hasSelection;
            LoadButton.IsEnabled = hasSelection;
        }

        private void OnAddProfileClicked(object sender, EventArgs e)
        {
            var newProfile = new Profile { Name = "Nový profil" };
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

                foreach (var variable in plc.Variables)
                {
                    var varCopy = new PLCVariable
                    {
                        Name = variable.Name,
                        ID = variable.ID,
                        RegisterList = variable.RegisterList,
                        Unit = variable.Unit,
                        IsWritable = variable.IsWritable,
                        ShowInGraph = variable.ShowInGraph,
                        ShowAsText = variable.ShowAsText,
                        ColorIndex = variable.ColorIndex
                    };
                    plcCopy.Variables.Add(varCopy);
                }

                foreach (var group in plc.GraphGroups)
                {
                    var groupCopy = new PLCGraphGroup
                    {
                        Name = group.Name,
                        YAxisUnit = group.YAxisUnit,
                        VariableIDs = new List<string>(group.VariableIDs)
                    };
                    plcCopy.GraphGroups.Add(groupCopy);
                }

                profileCopy.PLCs.Add(plcCopy);
            }

            StartEditingProfile(profileCopy);
        }

        private void StartEditingProfile(Profile profile)
        {
            currentEditingProfile = profile;
            EditSection.BindingContext = currentEditingProfile;

            ProfilesCollection.IsVisible = false;
            AddButton.IsVisible = false;
            EditButton.IsVisible = false;
            DeleteButton.IsVisible = false;
            LoadButton.IsVisible = false;
            EditSection.IsVisible = true;
        }

        private void OnAddPLCClicked(object sender, EventArgs e)
        {
            currentEditingProfile?.PLCs.Add(new PLCConfig { Port = 502, ID = 1 });
        }

        private void OnRemovePLCClicked(object sender, EventArgs e)
        {
            if (sender is Button btn && btn.BindingContext is PLCConfig plc)
            {
                currentEditingProfile?.PLCs.Remove(plc);
            }
        }

        private void OnAddVariableClicked(object sender, EventArgs e)
        {
            if (sender is Button btn && btn.BindingContext is PLCConfig plc)
            {
                plc.Variables.Add(new PLCVariable
                {
                    Name = string.Empty,
                    ID = string.Empty,
                    RegisterList = string.Empty,
                    Unit = "°C",
                    IsWritable = false,
                    ShowInGraph = false,
                    ShowAsText = false,
                    ColorIndex = 0
                });
            }
        }

        private void OnRemoveVariableClicked(object sender, EventArgs e)
        {
            if (sender is Button btn && btn.BindingContext is PLCVariable variable)
            {
                foreach (var plc in selectedProfile?.PLCs ?? new())
                {
                    if (plc.Variables.Contains(variable))
                    {
                        plc.Variables.Remove(variable);
                        break;
                    }
                }
                if (currentEditingProfile?.PLCs.Any(p => p.Variables.Contains(variable)) == true)
                {
                    currentEditingProfile.PLCs.First(p => p.Variables.Contains(variable)).Variables.Remove(variable);
                }
                ProfileManager.SaveProfiles();
            }
        }

        private void OnAddGraphClicked(object sender, EventArgs e)
        {
            RefreshVariablesAndIDs();

            if (sender is Button btn && btn.BindingContext is PLCConfig plc)
            {
                var newGraph = new PLCGraphGroup
                {
                    Name = $"Graf {plc.GraphGroups.Count + 1}",
                    YAxisUnit = "°C",
                    VariableIDs = new List<string>()
                };

                plc.GraphGroups.Add(newGraph);
            }
        }

        private void OnRemoveGraphClicked(object sender, EventArgs e)
        {
            if (sender is Button btn && btn.BindingContext is PLCGraphGroup graphToRemove)
            {
                foreach (var plc in currentEditingProfile?.PLCs ?? new())
                {
                    if (plc.GraphGroups.Contains(graphToRemove))
                    {
                        plc.GraphGroups.Remove(graphToRemove);
                        break;
                    }
                }
            }
        }

        private void OnSaveProfileClicked(object sender, EventArgs e)
        {
            RefreshVariablesAndIDs();

            if (currentEditingProfile == null) return;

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

                int uiIndex = Profiles.IndexOf(selectedProfile);
                if (uiIndex >= 0)
                    Profiles[uiIndex] = currentEditingProfile;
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
            UpdateButtonStates();
        }

        private async void OnDeleteProfileClicked(object sender, EventArgs e)
        {
            if (selectedProfile == null) return;
            bool confirm = await DisplayAlert("Zmazať profil",
                                              $"Naozaj zmazať profil '{selectedProfile.Name}'?",
                                              "Áno", "Nie");
            if (!confirm) return;

            ProfileManager.Profiles.Remove(selectedProfile);
            Profiles.Remove(selectedProfile);
            selectedProfile = null;
            UpdateButtonStates();

            ProfileManager.SaveProfiles();
        }

        private async void OnLoadProfileClicked(object sender, EventArgs e)
        {
            if (selectedProfile == null) return;
            Preferences.Default.Set("LastProfileName", selectedProfile.Name);
            await Shell.Current.GoToAsync($"//MainPage?profile={Uri.EscapeDataString(selectedProfile.Name)}");
        }

        private void OnGraphVariableCheckedChanged(object sender, CheckedChangedEventArgs e)
        {
            if (sender is CheckBox checkBox && checkBox.BindingContext is PLCVariable variable)
            {
                // ✅ OPRAVENÉ - lepšie hľadanie parent Frame/Border elementu
                Element parent = checkBox.Parent as Element;
                while (parent != null && !(parent is Border))
                {
                    parent = parent.Parent as Element;
                }

                if (parent is Border graphBorder && graphBorder.BindingContext is PLCGraphGroup graph)
                {
                    if (e.Value)
                    {
                        if (!graph.VariableIDs.Contains(variable.ID))
                            graph.VariableIDs.Add(variable.ID);
                    }
                    else
                    {
                        graph.VariableIDs.Remove(variable.ID);
                    }

                    System.Diagnostics.Debug.WriteLine($"Graf '{graph.Name}' - Variable '{variable.Name}' - Checked: {e.Value}");
                    System.Diagnostics.Debug.WriteLine($"VariableIDs: [{string.Join(", ", graph.VariableIDs)}]");
                }
            }
        }

        private void RefreshVariablesAndIDs()
        {
            if (currentEditingProfile == null) return;

            foreach (var plc in currentEditingProfile.PLCs)
            {
                foreach (var variable in plc.Variables)
                {
                    variable.Registers.Clear();

                    if (!string.IsNullOrWhiteSpace(variable.RegisterList))
                    {
                        var parts = variable.RegisterList.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (var p in parts)
                        {
                            if (ushort.TryParse(p.Trim(), out ushort addr))
                                variable.Registers.Add(addr);
                        }
                    }

                    // Ak ID nie je vyplnené, vygeneruj ho
                    if (string.IsNullOrWhiteSpace(variable.ID))
                    {
                        variable.ID = variable.Name.Replace(" ", "_") + "_" + Guid.NewGuid().ToString("N")[..6];
                    }
                    
                    // Debug output
                    System.Diagnostics.Debug.WriteLine($"Variable '{variable.Name}' has ID '{variable.ID}' with {variable.Registers.Count} registers");
                }
            }
        }
    }
}