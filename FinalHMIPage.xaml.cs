using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Xaml;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HMI_TemperatureControl.Models;
using System.Windows.Input;
using System;
using System.Collections.Generic;
using Microsoft.Maui.Storage;
using Microsoft.Maui.Controls.Shapes;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
using LiveChartsCore.SkiaSharpView.Maui;

namespace HMI_TemperatureControl.Views
{
    [QueryProperty(nameof(ProfileName), "profile")]
    [QueryProperty(nameof(LayoutFilePath), "layout")]
    public partial class FinalHMIPage : ContentPage, INotifyPropertyChanged
    {
        // Command backing fields
        private ICommand _backCommand = null!;
        private ICommand _settingsCommand = null!;
        private ICommand _toggleEditModeCommand = null!;
        private ICommand _addComponentCommand = null!;
        private ICommand _saveLayoutCommand = null!;

        private readonly List<TemperatureViewModel> _activeViewModels = new();
        private readonly List<View> _placedElements = new();
        private string _profileName = string.Empty;
        private string _layoutFilePath = string.Empty;
        private string _connectionStatus = "Initializing...";
        private Microsoft.Maui.Graphics.Color _connectionStatusColor = Microsoft.Maui.Graphics.Colors.Orange;
        private string? _schemaImageSource;
        private bool _isEditMode = false;
        private object? _selectedComponent = null;

        public ObservableCollection<DisplayVariable> DisplayVariables { get; set; } = new();
        public ObservableCollection<GraphDisplayViewModel> DisplayGraphs { get; set; } = new();
        public ObservableCollection<HMIVariableViewModel> AvailableVariables { get; set; } = new();
        public ObservableCollection<HMIComponentType> AvailableComponentTypes { get; set; } = new();

        // Command Properties s debug logovaním
        public ICommand BackCommand 
        { 
            get 
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] BackCommand accessed");
                return _backCommand;
            }
            private set => _backCommand = value;
        }

        public ICommand SettingsCommand 
        { 
            get 
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] SettingsCommand accessed");
                return _settingsCommand;
            }
            private set => _settingsCommand = value;
        }

        public ICommand ToggleEditModeCommand 
        { 
            get 
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] ToggleEditModeCommand accessed");
                return _toggleEditModeCommand;
            }
            private set => _toggleEditModeCommand = value;
        }

        public ICommand AddComponentCommand 
        { 
            get 
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] AddComponentCommand accessed");
                return _addComponentCommand;
            }
            private set => _addComponentCommand = value;
        }

        public ICommand SaveLayoutCommand 
        { 
            get 
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] SaveLayoutCommand accessed");
                return _saveLayoutCommand;
            }
            private set => _saveLayoutCommand = value;
        }

        // Properties
        public string ProfileName
        {
            get => _profileName;
            set { _profileName = value; OnPropertyChanged(); UpdateTitle(); }
        }

        public string LayoutFilePath
        {
            get => _layoutFilePath;
            set { _layoutFilePath = value; OnPropertyChanged(); }
        }

        public string ConnectionStatus
        {
            get => _connectionStatus;
            set { _connectionStatus = value; OnPropertyChanged(); }
        }

        public Microsoft.Maui.Graphics.Color ConnectionStatusColor
        {
            get => _connectionStatusColor;
            set { _connectionStatusColor = value; OnPropertyChanged(); }
        }

        public string? SchemaImageSource
        {
            get => _schemaImageSource;
            set { _schemaImageSource = value; OnPropertyChanged(); }
        }

        public bool IsEditMode
        {
            get => _isEditMode;
            set 
            { 
                _isEditMode = value; 
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanvasWidth));
                OnPropertyChanged(nameof(ComponentPanelWidth));
                OnPropertyChanged(nameof(EditModeBackgroundColor));
            }
        }

        public GridLength CanvasWidth => IsEditMode ? new GridLength(0.7, GridUnitType.Star) : new GridLength(1, GridUnitType.Star);
        public GridLength ComponentPanelWidth => IsEditMode ? new GridLength(0.3, GridUnitType.Star) : new GridLength(0, GridUnitType.Absolute);
        public Microsoft.Maui.Graphics.Color EditModeBackgroundColor => IsEditMode ? Microsoft.Maui.Graphics.Colors.Green : Microsoft.Maui.Graphics.Colors.DarkSlateGray;

        public FinalHMIPage()
        {
            System.Diagnostics.Debug.WriteLine("[FinalHMI] Constructor started");
            
            InitializeComponent();
            
            // Initialize commands BEFORE setting BindingContext
            InitializeCommands();
            InitializeComponentTypes();
            
            // Set BindingContext AFTER commands are initialized
            BindingContext = this;
            
            UpdateTitle();
            
            // Subscribe to DataCache updates
            DataCacheService.ValueChanged += OnDataCacheValueChanged;
            
            System.Diagnostics.Debug.WriteLine("[FinalHMI] Constructor completed");
        }

        private void InitializeCommands()
        {
            System.Diagnostics.Debug.WriteLine("[FinalHMI] Initializing commands");
            
            BackCommand = new Command(async () => await GoBack());
            SettingsCommand = new Command(async () => await ShowSettings());
            ToggleEditModeCommand = new Command(() => ToggleEditMode());
            AddComponentCommand = new Command<HMIComponentType>(async (component) => await AddComponent(component));
            SaveLayoutCommand = new Command(async () => await SaveLayout());
            
            System.Diagnostics.Debug.WriteLine("[FinalHMI] Commands initialized");
        }

        private void InitializeComponentTypes()
        {
            AvailableComponentTypes.Clear();
            AvailableComponentTypes.Add(new HMIComponentType { Name = "📊 Temperature Graph", Type = "Graph" });
            AvailableComponentTypes.Add(new HMIComponentType { Name = "🌡️ Temperature Value", Type = "Value" });
            AvailableComponentTypes.Add(new HMIComponentType { Name = "🎛️ Control Panel", Type = "Control" });
        }

        // Command implementations with debug logging
        private async Task GoBack()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] *** Back button clicked ***");
                if (Navigation != null && Navigation.NavigationStack.Count > 1)
                {
                    await Navigation.PopAsync();
                    System.Diagnostics.Debug.WriteLine("[FinalHMI] Navigation.PopAsync() executed");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[FinalHMI] Navigation is null or no pages to pop");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Error in GoBack: {ex.Message}");
                await DisplayAlert("Navigation Error", $"Could not navigate back: {ex.Message}", "OK");
            }
        }

        private async Task ShowSettings()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] *** Settings button clicked ***");
                await DisplayAlert("Settings", "Settings functionality will be implemented here.", "OK");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Error in ShowSettings: {ex.Message}");
            }
        }

        private void ToggleEditMode()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] *** Toggle edit mode clicked - Current: {IsEditMode} ***");
                IsEditMode = !IsEditMode;
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Edit mode toggled to: {IsEditMode}");
                
                if (IsEditMode)
                {
                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        await DisplayAlert("Edit Mode", "Edit mode enabled. You can now add components and modify the layout.", "OK");
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Error in ToggleEditMode: {ex.Message}");
            }
        }

        private async Task AddComponent(HMIComponentType componentType)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] *** Add component clicked: {componentType?.Name} ***");
                if (componentType == null) return;

                _selectedComponent = componentType;
                await DisplayAlert("Component Selected", 
                    $"Selected: {componentType.Name}\nNow tap on the canvas to place it.", "OK");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Error in AddComponent: {ex.Message}");
            }
        }

        private async Task SaveLayout()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] *** Save layout button clicked ***");
                await DisplayAlert("Save Layout", "Layout saving functionality will be implemented here.", "OK");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Error in SaveLayout: {ex.Message}");
            }
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            
            System.Diagnostics.Debug.WriteLine("[FinalHMI] OnAppearing called");
            
            // Pridanie fallback event handlerov pre tlačidlá
            AddButtonEventHandlers();
            
            LoadProfileData();
            System.Diagnostics.Debug.WriteLine($"[FinalHMI] Page appeared, ProfileName: {ProfileName}");
        }

        private void AddButtonEventHandlers()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] Adding fallback button event handlers");
                
                // Nájdite všetky tlačidlá v page a pridajte im event handlery
                var buttons = this.GetVisualTreeDescendants().OfType<Button>().ToList();
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Found {buttons.Count} buttons on page");
                
                foreach (var button in buttons)
                {
                    if (button.Text?.Contains("Back") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[FinalHMI] Back button clicked via event handler");
                            await GoBack();
                        };
                        System.Diagnostics.Debug.WriteLine("[FinalHMI] Back button event handler added");
                    }
                    else if (button.Text?.Contains("Settings") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[FinalHMI] Settings button clicked via event handler");
                            await ShowSettings();
                        };
                        System.Diagnostics.Debug.WriteLine("[FinalHMI] Settings button event handler added");
                    }
                    else if (button.Text?.Contains("Edit Mode") == true)
                    {
                        button.Clicked += (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[FinalHMI] Edit Mode button clicked via event handler");
                            ToggleEditMode();
                        };
                        System.Diagnostics.Debug.WriteLine("[FinalHMI] Edit Mode button event handler added");
                    }
                    else if (button.Text?.Contains("Save Layout") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[FinalHMI] Save Layout button clicked via event handler");
                            await SaveLayout();
                        };
                        System.Diagnostics.Debug.WriteLine("[FinalHMI] Save Layout button event handler added");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Error adding button event handlers: {ex.Message}");
            }
        }

        // Zostávajúce metódy zostávajú rovnaké...
        private void OnCanvasTapped(object sender, TappedEventArgs e)
        {
            if (!IsEditMode) return;

            var point = e.GetPosition(OverlayCanvas);
            if (!point.HasValue) return;

            if (_selectedComponent is HMIComponentType componentType)
            {
                PlaceComponentOnCanvas(componentType, point.Value.X, point.Value.Y);
                _selectedComponent = null;
            }
            else if (_selectedComponent is HMIVariableViewModel variable)
            {
                PlaceVariableOnCanvas(variable, point.Value.X, point.Value.Y);
                _selectedComponent = null;
                VariableList.SelectedItem = null;
            }
        }

        private void LoadProfileData()
        {
            if (string.IsNullOrEmpty(ProfileName)) 
            {
                System.Diagnostics.Debug.WriteLine("[FinalHMI] No profile name provided");
                ConnectionStatus = "No Profile Selected";
                ConnectionStatusColor = Microsoft.Maui.Graphics.Colors.Orange;
                return;
            }

            var profile = ProfileManager.GetProfile(ProfileName);
            if (profile != null)
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Loading profile '{ProfileName}' with {profile.PLCs.Count} PLCs");
                
                AvailableVariables.Clear();
                DisplayVariables.Clear();

                foreach (var vm in _activeViewModels)
                {
                    vm.Dispose();
                }
                _activeViewModels.Clear();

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
                            variable.ID = variable.Name.Replace(" ", "_") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                        }

                        var hmiVar = new HMIVariableViewModel
                        {
                            Name = variable.Name,
                            Unit = variable.Unit,
                            Color = PLCConfig.GetVariableColor(variable),
                            CurrentValue = 0,
                            VariableID = variable.ID
                        };

                        if (DataCacheService.TryGetValue(variable.ID, out float currentValue))
                        {
                            hmiVar.CurrentValue = currentValue;
                        }

                        AvailableVariables.Add(hmiVar);
                    }
                }

                for (int i = 0; i < profile.PLCs.Count; i++)
                {
                    var plcConfig = profile.PLCs[i];
                    System.Diagnostics.Debug.WriteLine($"[FinalHMI] Starting TemperatureViewModel for PLC {plcConfig.IP}");
                    var vm = new TemperatureViewModel(plcConfig, i);
                    _activeViewModels.Add(vm);
                }

                UpdateConnectionStatus();
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Profile loaded: {AvailableVariables.Count} variables, {_activeViewModels.Count} PLCs");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Profile '{ProfileName}' not found");
                ConnectionStatus = "Profile Not Found";
                ConnectionStatusColor = Microsoft.Maui.Graphics.Colors.Red;
            }
        }

        // Implementácia INotifyPropertyChanged
        public event PropertyChangedEventHandler? PropertyChanged;
        
        protected void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        // Ostatné metódy zostávajú rovnaké ako v pôvodnom kóde...
        // (PlaceComponentOnCanvas, CreateAndPlaceGraph, UpdateConnectionStatus, atď.)
    }

    // Triedy HMIComponentType a GraphDisplayViewModel zostávajú rovnaké
    public class HMIComponentType
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
    }

    public class GraphDisplayViewModel : INotifyPropertyChanged
    {
        // Implementácia zostáva rovnaká ako v pôvodnom kóde
        public event PropertyChangedEventHandler? PropertyChanged;
        public void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}