using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Collections.Generic;

namespace HMI_TemperatureControl.Views
{
    public class GraphGroupViewModel : INotifyPropertyChanged
    {
        public string Name { get; set; } = string.Empty;
        public string YAxisUnit { get; set; } = string.Empty;
        public int VariableCount { get; set; }
        public PLCGraphGroup SourceGroup { get; set; } = null!;

        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class LayoutData
    {
        public string ProfileName { get; set; } = string.Empty;
        public string SchemaImagePath { get; set; } = string.Empty;
        public List<DisplayVariableData> DisplayVariables { get; set; } = new();
        public List<GraphData> DisplayGraphs { get; set; } = new();
    }

    public class DisplayVariableData
    {
        public string VariableID { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
    }

    public class GraphData
    {
        public string Title { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public List<string> AssignedVariableIDs { get; set; } = new();
        public string YAxisUnit { get; set; } = string.Empty;
    }

    public class DisplayVariable
    {
        public string VariableID { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public double CurrentValue { get; set; }
        public Microsoft.Maui.Graphics.Color ValueColor { get; set; } = Microsoft.Maui.Graphics.Colors.White;
    }

    public partial class FinalHMISettingsPage : ContentPage
    {
        private string _currentSchemaPath = "No schema loaded";
        private string _currentProfileName = "No profile loaded";
        private string _statusSummary = "Ready to configure...";
        private Profile? _selectedProfile;

        public ObservableCollection<string> AvailableProfiles { get; set; } = new();
        public ObservableCollection<GraphGroupViewModel> AvailableGraphGroups { get; set; } = new();

        public string CurrentSchemaPath
        {
            get => _currentSchemaPath;
            set { _currentSchemaPath = value; OnPropertyChanged(); UpdateStatusSummary(); }
        }

        public string CurrentProfileName
        {
            get => _currentProfileName;
            set { _currentProfileName = value; OnPropertyChanged(); UpdateStatusSummary(); }
        }

        public string StatusSummary
        {
            get => _statusSummary;
            set { _statusSummary = value; OnPropertyChanged(); }
        }

        public Profile? SelectedProfile
        {
            get => _selectedProfile;
            set { _selectedProfile = value; OnPropertyChanged(); }
        }

        // Add this new property for the Picker binding
        private string? _selectedProfileName;
        public string? SelectedProfileName
        {
            get => _selectedProfileName;
            set { _selectedProfileName = value; OnPropertyChanged(); }
        }

        // Commands
        public ICommand BackCommand { get; private set; } = null!;
        public ICommand SaveCommand { get; private set; } = null!;
        public ICommand BrowseSchemaCommand { get; private set; } = null!;
        public ICommand RemoveSchemaCommand { get; private set; } = null!;
        public ICommand LoadProfileCommand { get; private set; } = null!;
        public ICommand SelectProfileCommand { get; private set; } = null!;
        public ICommand AddGraphTemplateCommand { get; private set; } = null!;
        public ICommand ExportLayoutCommand { get; private set; } = null!;
        public ICommand ImportLayoutCommand { get; private set; } = null!;
        public ICommand ClearLayoutCommand { get; private set; } = null!;

        // Reference to parent FinalHMIPage
        private FinalHMIPage? _parentPage;

        public FinalHMISettingsPage(FinalHMIPage parentPage)
        {
            InitializeComponent();
            BindingContext = this;
            _parentPage = parentPage;
            
            InitializeCommands();
            LoadCurrentSettings();
            LoadAvailableProfiles();
        }

        private void InitializeCommands()
        {
            BackCommand = new Command(async () => {
                System.Diagnostics.Debug.WriteLine("[Settings] Back command executed");
                await GoBack();
            });
            
            SaveCommand = new Command(async () => {
                System.Diagnostics.Debug.WriteLine("[Settings] Save command executed");
                await SaveSettings();
            });
            
            BrowseSchemaCommand = new Command(async () => {
                System.Diagnostics.Debug.WriteLine("[Settings] Browse schema command executed");
                await BrowseSchemaImage();
            });
            
            RemoveSchemaCommand = new Command(() => {
                System.Diagnostics.Debug.WriteLine("[Settings] Remove schema command executed");
                RemoveSchemaImage();
            });
            
            LoadProfileCommand = new Command(async () => {
                System.Diagnostics.Debug.WriteLine("[Settings] Load profile command executed");
                await LoadProfileFromFile();
            });
            
            SelectProfileCommand = new Command(() => {
                System.Diagnostics.Debug.WriteLine("[Settings] Select profile command executed");
                SelectExistingProfile();
            });
            
            AddGraphTemplateCommand = new Command<GraphGroupViewModel>(async (group) => {
                System.Diagnostics.Debug.WriteLine($"[Settings] Add graph template command executed for: {group?.Name}");
                await AddGraphTemplate(group);
            });
            
            ExportLayoutCommand = new Command(async () => {
                System.Diagnostics.Debug.WriteLine("[Settings] Export layout command executed");
                await ExportLayout();
            });
            
            ImportLayoutCommand = new Command(async () => {
                System.Diagnostics.Debug.WriteLine("[Settings] Import layout command executed");
                await ImportLayout();
            });
            
            ClearLayoutCommand = new Command(async () => {
                System.Diagnostics.Debug.WriteLine("[Settings] Clear layout command executed");
                await ClearLayout();
            });
        }

        private void LoadCurrentSettings()
        {
            // Load current schema path
            var schemaPath = Preferences.Default.Get($"HMI_Schema_{_parentPage?.ProfileName}", string.Empty);
            CurrentSchemaPath = string.IsNullOrEmpty(schemaPath) ? "No schema loaded" : Path.GetFileName(schemaPath);
            
            // Load current profile name
            CurrentProfileName = _parentPage?.ProfileName ?? "No profile loaded";
        }

        private void LoadAvailableProfiles()
        {
            ProfileManager.LoadProfiles();
            AvailableProfiles.Clear();
            
            foreach (var profile in ProfileManager.Profiles)
            {
                AvailableProfiles.Add(profile.Name);
            }
            
            // Debug output
            System.Diagnostics.Debug.WriteLine($"[Settings] Loaded {AvailableProfiles.Count} profiles: {string.Join(", ", AvailableProfiles)}");
        }

        private void LoadGraphGroupsFromProfile(Profile profile)
        {
            AvailableGraphGroups.Clear();
            
            foreach (var plc in profile.PLCs)
            {
                foreach (var graphGroup in plc.GraphGroups)
                {
                    var viewModel = new GraphGroupViewModel
                    {
                        Name = $"{plc.Name} - {graphGroup.Name}",
                        YAxisUnit = graphGroup.YAxisUnit,
                        VariableCount = graphGroup.VariableIDs.Count,
                        SourceGroup = graphGroup
                    };
                    AvailableGraphGroups.Add(viewModel);
                }
            }
            
            UpdateStatusSummary();
        }

        private async Task BrowseSchemaImage()
        {
            try
            {
                var customFileType = new FilePickerFileType(
                    new Dictionary<DevicePlatform, IEnumerable<string>>
                    {
                        { DevicePlatform.iOS, new[] { "public.image" } },
                        { DevicePlatform.Android, new[] { "image/*" } },
                        { DevicePlatform.WinUI, new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif" } },
                        { DevicePlatform.Tizen, new[] { "image/*" } },
                        { DevicePlatform.macOS, new[] { "public.image" } },
                    });

                var options = new PickOptions
                {
                    PickerTitle = "Select Schema Image",
                    FileTypes = customFileType,
                };

                var result = await FilePicker.Default.PickAsync(options);
                if (result != null)
                {
                    // Copy file to app data directory
                    var localPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), 
                                                 $"schema_{_parentPage?.ProfileName}_{Path.GetFileName(result.FileName)}");
                    
                    using var sourceStream = await result.OpenReadAsync();
                    using var targetStream = File.Create(localPath);
                    await sourceStream.CopyToAsync(targetStream);
                    
                    // Save path in preferences
                    Preferences.Default.Set($"HMI_Schema_{_parentPage?.ProfileName}", localPath);
                    CurrentSchemaPath = Path.GetFileName(localPath);
                    
                    await DisplayAlert("Success", "Schema image uploaded successfully!", "OK");
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to load schema image: {ex.Message}", "OK");
            }
        }

        private void RemoveSchemaImage()
        {
            var schemaKey = $"HMI_Schema_{_parentPage?.ProfileName}";
            var schemaPath = Preferences.Default.Get(schemaKey, string.Empty);
            
            if (!string.IsNullOrEmpty(schemaPath) && File.Exists(schemaPath))
            {
                try
                {
                    File.Delete(schemaPath);
                }
                catch { /* Ignore deletion errors */ }
            }
            
            Preferences.Default.Remove(schemaKey);
            CurrentSchemaPath = "No schema loaded";
        }

        private async Task LoadProfileFromFile()
        {
            try
            {
                var customFileType = new FilePickerFileType(
                    new Dictionary<DevicePlatform, IEnumerable<string>>
                    {
                        { DevicePlatform.iOS, new[] { "public.json" } },
                        { DevicePlatform.Android, new[] { "application/json", "text/json" } },
                        { DevicePlatform.WinUI, new[] { ".json" } },
                        { DevicePlatform.Tizen, new[] { "application/json" } },
                        { DevicePlatform.macOS, new[] { "public.json" } },
                    });

                var options = new PickOptions
                {
                    PickerTitle = "Select Profile JSON File",
                    FileTypes = customFileType,
                };

                var result = await FilePicker.Default.PickAsync(options);
                if (result != null)
                {
                    var jsonContent = await File.ReadAllTextAsync(result.FullPath);
                    var profile = JsonSerializer.Deserialize<Profile>(jsonContent);
                    
                    if (profile != null)
                    {
                        // Add to ProfileManager if not exists
                        var existingProfile = ProfileManager.GetProfile(profile.Name);
                        if (existingProfile == null)
                        {
                            ProfileManager.Profiles.Add(profile);
                            ProfileManager.SaveProfiles();
                            LoadAvailableProfiles();
                        }
                        
                        SelectedProfile = profile;
                        CurrentProfileName = profile.Name;
                        LoadGraphGroupsFromProfile(profile);
                        
                        await DisplayAlert("Success", $"Profile '{profile.Name}' loaded successfully!", "OK");
                    }
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to load profile: {ex.Message}", "OK");
            }
        }

        // Fix the SelectExistingProfile method
        private void SelectExistingProfile()
        {
            if (!string.IsNullOrEmpty(SelectedProfileName))
            {
                var profile = ProfileManager.GetProfile(SelectedProfileName);
                if (profile != null)
                {
                    SelectedProfile = profile;
                    CurrentProfileName = profile.Name;
                    LoadGraphGroupsFromProfile(profile);
                    
                    // Notify that profile was selected
                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        await DisplayAlert("Profile Selected", $"Profile '{profile.Name}' selected successfully!", "OK");
                    });
                }
            }
        }

        private async Task AddGraphTemplate(GraphGroupViewModel? graphGroup)
        {
            if (graphGroup?.SourceGroup == null || _parentPage == null) return;

            try
            {
                // Create a new graph display based on the template
                var graphDisplay = new GraphDisplayViewModel
                {
                    Title = graphGroup.Name,
                    X = 50 + (new Random().NextDouble() * 200), // Random position
                    Y = 50 + (new Random().NextDouble() * 200)
                };

                // Configure Y-axis unit
                graphDisplay.YAxes = new[]
                {
                    new LiveChartsCore.SkiaSharpView.Axis
                    {
                        Name = graphGroup.YAxisUnit,
                        LabelsPaint = new LiveChartsCore.SkiaSharpView.Painting.SolidColorPaint(SkiaSharp.SKColors.White),
                        NamePaint = new LiveChartsCore.SkiaSharpView.Painting.SolidColorPaint(SkiaSharp.SKColors.White)
                    }
                };

                // Assign variables from the template
                foreach (var variableId in graphGroup.SourceGroup.VariableIDs)
                {
                    graphDisplay.AssignedVariableIDs.Add(variableId);
                }

                // Add to parent page through public method
                var graphElement = _parentPage.CreateGraphUIElement(graphDisplay);
                Microsoft.Maui.Controls.AbsoluteLayout.SetLayoutBounds(graphElement, 
                    new Microsoft.Maui.Graphics.Rect(graphDisplay.X, graphDisplay.Y, 300, 200));
                
                _parentPage.AddGraphToCanvas(graphElement, graphDisplay);
                
                await DisplayAlert("Success", $"Graph '{graphGroup.Name}' added to canvas!", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to add graph: {ex.Message}", "OK");
            }
        }

        private async Task ExportLayout()
        {
            if (_parentPage == null) return;

            try
            {
                var layoutData = new LayoutData
                {
                    ProfileName = _parentPage.ProfileName,
                    SchemaImagePath = CurrentSchemaPath,
                    DisplayVariables = _parentPage.DisplayVariables.Select(v => new DisplayVariableData
                    {
                        VariableID = v.VariableID,
                        X = v.X,
                        Y = v.Y,
                        Name = v.Name,
                        Unit = v.Unit
                    }).ToList(),
                    DisplayGraphs = _parentPage.DisplayGraphs.Select(g => new GraphData
                    {
                        Title = g.Title,
                        X = g.X,
                        Y = g.Y,
                        AssignedVariableIDs = g.AssignedVariableIDs.ToList(),
                        YAxisUnit = g.YAxes?.FirstOrDefault()?.Name ?? "Value"
                    }).ToList()
                };

                var json = JsonSerializer.Serialize(layoutData, new JsonSerializerOptions { WriteIndented = true });
                var fileName = $"HMI_Layout_{_parentPage.ProfileName}_{DateTime.Now:yyyyMMdd_HHmmss}.json";
                
                // Use platform-specific storage
                var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                var filePath = Path.Combine(documentsPath, fileName);
                
                await File.WriteAllTextAsync(filePath, json);
                
                // Also save to app data for quick access
                var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), fileName);
                await File.WriteAllTextAsync(appDataPath, json);
                
                await DisplayAlert("Success", $"Layout exported successfully!\n\nSaved to:\n{filePath}\n\nAlso available in app data for import.", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to export layout: {ex.Message}", "OK");
            }
        }

        private async Task ImportLayout()
        {
            try
            {
                var customFileType = new FilePickerFileType(
                    new Dictionary<DevicePlatform, IEnumerable<string>>
                    {
                        { DevicePlatform.iOS, new[] { "public.json" } },
                        { DevicePlatform.Android, new[] { "application/json", "text/json" } },
                        { DevicePlatform.WinUI, new[] { ".json" } },
                        { DevicePlatform.Tizen, new[] { "application/json" } },
                        { DevicePlatform.macOS, new[] { "public.json" } },
                    });

                var options = new PickOptions
                {
                    PickerTitle = "Select Layout JSON File",
                    FileTypes = customFileType,
                };

                var result = await FilePicker.Default.PickAsync(options);
                if (result != null)
                {
                    var jsonContent = await File.ReadAllTextAsync(result.FullPath);
                    var layoutData = JsonSerializer.Deserialize<LayoutData>(jsonContent);
                    
                    if (layoutData != null && _parentPage != null)
                    {
                        // Clear current layout
                        _parentPage.ClearCanvas();
                        
                        // Import variables
                        foreach (var varData in layoutData.DisplayVariables)
                        {
                            var displayVar = new DisplayVariable
                            {
                                VariableID = varData.VariableID,
                                Name = varData.Name,
                                Unit = varData.Unit,
                                X = varData.X,
                                Y = varData.Y,
                                CurrentValue = 0, // Will be updated from cache
                                ValueColor = Microsoft.Maui.Graphics.Colors.White
                            };
                            
                            _parentPage.DisplayVariables.Add(displayVar);
                        }
                        
                        // Import graphs
                        foreach (var graphData in layoutData.DisplayGraphs)
                        {
                            var graphDisplay = new GraphDisplayViewModel
                            {
                                Title = graphData.Title,
                                X = graphData.X,
                                Y = graphData.Y
                            };
                            
                            // Restore assigned variables
                            foreach (var variableId in graphData.AssignedVariableIDs)
                            {
                                graphDisplay.AssignedVariableIDs.Add(variableId);
                            }
                            
                            // Create UI element and add to canvas
                            var graphElement = _parentPage.CreateGraphUIElement(graphDisplay);
                            Microsoft.Maui.Controls.AbsoluteLayout.SetLayoutBounds(graphElement, 
                                new Microsoft.Maui.Graphics.Rect(graphData.X, graphData.Y, 300, 200));
                            
                            _parentPage.AddGraphToCanvas(graphElement, graphDisplay);
                        }
                        
                        // Update profile if specified
                        if (!string.IsNullOrEmpty(layoutData.ProfileName))
                        {
                            CurrentProfileName = layoutData.ProfileName;
                        }
                        
                        await DisplayAlert("Success", $"Layout imported successfully!\n\nVariables: {layoutData.DisplayVariables.Count}\nGraphs: {layoutData.DisplayGraphs.Count}", "OK");
                    }
                    else
                    {
                        await DisplayAlert("Error", "Invalid layout file format.", "OK");
                    }
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to import layout: {ex.Message}", "OK");
            }
        }

        private async Task ClearLayout()
        {
            if (_parentPage == null) return;

            var confirm = await DisplayAlert("Confirm", 
                "Are you sure you want to clear all elements from the canvas?\n\nThis action cannot be undone.", "Yes", "No");
            
            if (confirm)
            {
                _parentPage.ClearCanvas();
                await DisplayAlert("Success", "Canvas cleared successfully!", "OK");
            }
        }

        private async Task SaveSettings()
        {
            try
            {
                // Apply settings to parent page
                if (_parentPage != null && !string.IsNullOrEmpty(CurrentProfileName) && CurrentProfileName != "No profile loaded")
                {
                    _parentPage.ProfileName = CurrentProfileName;
                    
                    // Load schema image if available
                    var schemaPath = Preferences.Default.Get($"HMI_Schema_{CurrentProfileName}", string.Empty);
                    if (!string.IsNullOrEmpty(schemaPath) && File.Exists(schemaPath))
                    {
                        _parentPage.SchemaImageSource = schemaPath;
                    }
                    
                    // Reload profile data through public method
                    _parentPage.RefreshProfileData();
                }
                
                // Save last used profile
                Preferences.Default.Set("LastUsedProfile", CurrentProfileName);
                
                await DisplayAlert("Success", "Settings saved successfully!", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to save settings: {ex.Message}", "OK");
            }
        }

        private async Task GoBack()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[Settings] Attempting to navigate back");
                
                if (Navigation.NavigationStack.Count > 1)
                {
                    await Navigation.PopAsync();
                    System.Diagnostics.Debug.WriteLine("[Settings] Successfully navigated back");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[Settings] No previous page to navigate back to");
                    await DisplayAlert("Navigation", "No previous page to go back to.", "OK");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Settings] Error navigating back: {ex.Message}");
                await DisplayAlert("Navigation Error", $"Could not navigate back: {ex.Message}", "OK");
            }
        }

        private void UpdateStatusSummary()
        {
            var summary = $"Schema: {(CurrentSchemaPath == "No schema loaded" ? "None" : "Loaded")}\n";
            summary += $"Profile: {CurrentProfileName}\n";
            summary += $"Available Graphs: {AvailableGraphGroups.Count}\n";
            summary += $"Variables: {_parentPage?.AvailableVariables.Count ?? 0}";
            
            StatusSummary = summary;
        }

        protected override void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            base.OnPropertyChanged(propertyName);
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            System.Diagnostics.Debug.WriteLine("[Settings] OnAppearing called");
            
            // Add fallback button event handlers
            AddButtonEventHandlers();
        }

        private void AddButtonEventHandlers()
        {
            try
            {
                var buttons = this.GetVisualTreeDescendants().OfType<Button>().ToList();
                System.Diagnostics.Debug.WriteLine($"[Settings] Found {buttons.Count} buttons on page");
                
                foreach (var button in buttons)
                {
                    System.Diagnostics.Debug.WriteLine($"[Settings] Found button with text: '{button.Text}'");
                    
                    if (button.Text?.Contains("Back") == true || button.Text?.Contains("←") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[Settings] *** BACK CLICKED VIA EVENT HANDLER ***");
                            await GoBack();
                        };
                    }
                    else if (button.Text?.Contains("Save") == true || button.Text?.Contains("💾") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[Settings] *** SAVE CLICKED VIA EVENT HANDLER ***");
                            await SaveSettings();
                        };
                    }
                    else if (button.Text?.Contains("Browse") == true || button.Text?.Contains("📁") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[Settings] *** BROWSE CLICKED VIA EVENT HANDLER ***");
                            await BrowseSchemaImage();
                        };
                    }
                    else if (button.Text?.Contains("Remove") == true || button.Text?.Contains("🗑️") == true)
                    {
                        button.Clicked += (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[Settings] *** REMOVE CLICKED VIA EVENT HANDLER ***");
                            RemoveSchemaImage();
                        };
                    }
                    else if (button.Text?.Contains("Load") == true || button.Text?.Contains("📂") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[Settings] *** LOAD CLICKED VIA EVENT HANDLER ***");
                            await LoadProfileFromFile();
                        };
                    }
                    else if (button.Text?.Contains("✓") == true)
                    {
                        button.Clicked += (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[Settings] *** SELECT PROFILE CLICKED VIA EVENT HANDLER ***");
                            SelectExistingProfile();
                        };
                    }
                    else if (button.Text?.Contains("Export") == true || button.Text?.Contains("💾") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[Settings] *** EXPORT CLICKED VIA EVENT HANDLER ***");
                            await ExportLayout();
                        };
                    }
                    else if (button.Text?.Contains("Import") == true || button.Text?.Contains("📂") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[Settings] *** IMPORT CLICKED VIA EVENT HANDLER ***");
                            await ImportLayout();
                        };
                    }
                    else if (button.Text?.Contains("Clear") == true || button.Text?.Contains("🗑️") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[Settings] *** CLEAR CLICKED VIA EVENT HANDLER ***");
                            await ClearLayout();
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Settings] ERROR in AddButtonEventHandlers: {ex.Message}");
            }
        }
    }
}