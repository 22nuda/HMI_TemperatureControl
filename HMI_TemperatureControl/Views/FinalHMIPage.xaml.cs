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
using System.Collections.Generic;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
using LiveChartsCore.SkiaSharpView.Maui;


namespace HMI_TemperatureControl.Views
{
    // Nové triedy
    public class HMIComponentType
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
    }

    public class GraphDisplayViewModel : INotifyPropertyChanged
    {
        private string _title = string.Empty;
        private double _x;
        private double _y;
        private ISeries[]? _series;

        public string Title 
        { 
            get => _title; 
            set { _title = value; OnPropertyChanged(); }
        }
        
        public double X 
        { 
            get => _x; 
            set { _x = value; OnPropertyChanged(); }
        }
        
        public double Y 
        { 
            get => _y; 
            set { _y = value; OnPropertyChanged(); }
        }

        // LiveCharts properties
        public ISeries[]? Series 
        { 
            get => _series; 
            set { _series = value; OnPropertyChanged(); }
        }

        public Axis[] XAxes { get; set; } = new Axis[]
        {
            new Axis 
            { 
                LabelsRotation = 0, 
                IsVisible = false 
            }
        };

        public Axis[] YAxes { get; set; } = new Axis[]
        {
            new Axis
            {
                Name = "Value",
                LabelsPaint = new SolidColorPaint(SKColors.White),
                NamePaint = new SolidColorPaint(SKColors.White)
            }
        };

        // Reference to actual graph data for real-time updates
        public GraphViewModel? ActualGraph { get; set; }
        
        // Data storage for the graph
        public ObservableCollection<ObservableValue> DataPoints { get; set; } = new();
        public List<string> AssignedVariableIDs { get; set; } = new();

        public Microsoft.Maui.Graphics.Rect LayoutBounds => new(X, Y, 300, 200);

        public void AddDataPoint(DateTime timestamp, float value)
        {
            DataPoints.Add(new ObservableValue(value));
            
            // Keep only last 50 points for performance
            if (DataPoints.Count > 50)
            {
                DataPoints.RemoveAt(0);
            }
            
            UpdateSeries();
        }

        public void AssignVariable(string variableId, string variableName, SKColor color)
        {
            if (!AssignedVariableIDs.Contains(variableId))
            {
                AssignedVariableIDs.Add(variableId);
                UpdateSeries();
            }
        }

        private void UpdateSeries()
        {
            var seriesList = new List<ISeries>();
            
            if (DataPoints.Any())
            {
                var lineSeries = new LineSeries<ObservableValue>
                {
                    Values = DataPoints,
                    Fill = null,
                    GeometrySize = 4,
                    Name = Title,
                    LineSmoothness = 0,
                    Stroke = new SolidColorPaint(SKColors.Yellow, 2),
                    GeometryFill = new SolidColorPaint(SKColors.Yellow),
                    GeometryStroke = new SolidColorPaint(SKColors.Yellow)
                };
                seriesList.Add(lineSeries);
            }
            
            Series = seriesList.ToArray();
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        public void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    [QueryProperty(nameof(ProfileName), "profile")]
    [QueryProperty(nameof(LayoutFilePath), "layout")]
    public partial class FinalHMIPage : ContentPage, INotifyPropertyChanged
    {
        private readonly List<TemperatureViewModel> _activeViewModels = new();
        private readonly List<View> _placedElements = new(); // Track placed UI elements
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

        public ICommand BackCommand { get; private set; } = null!;
        public ICommand SettingsCommand { get; private set; } = null!;
        public ICommand ToggleEditModeCommand { get; private set; } = null!;
        public ICommand AddComponentCommand { get; private set; } = null!;
        public ICommand SaveLayoutCommand { get; private set; } = null!;

        public FinalHMIPage()
        {
            InitializeComponent();
            BindingContext = this;
            
            InitializeCommands();
            InitializeComponentTypes();
            UpdateTitle();
            
            // Subscribe to DataCache updates
            DataCacheService.ValueChanged += OnDataCacheValueChanged;
        }

        private void InitializeCommands()
        {
            BackCommand = new Command(async () => await GoBack());
            SettingsCommand = new Command(async () => await ShowSettings());
            ToggleEditModeCommand = new Command(() => ToggleEditMode());
            AddComponentCommand = new Command<HMIComponentType>(async (component) => await AddComponent(component));
            SaveLayoutCommand = new Command(async () => await SaveLayout());
        }

        private void InitializeComponentTypes()
        {
            AvailableComponentTypes.Clear();
            AvailableComponentTypes.Add(new HMIComponentType { Name = "📊 Graph", Type = "Graph" });
            AvailableComponentTypes.Add(new HMIComponentType { Name = "📈 Value Display", Type = "Value" });
            AvailableComponentTypes.Add(new HMIComponentType { Name = "🎛️ Control Panel", Type = "Control" });
        }

        private void ToggleEditMode()
        {
            IsEditMode = !IsEditMode;
            
            if (IsEditMode)
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    await DisplayAlert("Edit Mode", "Edit mode enabled. You can now add components and modify the layout.", "OK");
                });
            }
        }

        private async Task AddComponent(HMIComponentType componentType)
        {
            if (componentType == null) return;

            _selectedComponent = componentType;
            await DisplayAlert("Component Selected", 
                $"Selected: {componentType.Name}\nNow tap on the canvas to place it.", "OK");
        }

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

        private void PlaceComponentOnCanvas(HMIComponentType componentType, double x, double y)
        {
            switch (componentType.Type)
            {
                case "Graph":
                    CreateAndPlaceGraph(x, y);
                    break;
                case "Value":
                    // For value components, we need to select a variable first
                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        await DisplayAlert("Select Variable", 
                            "Please select a variable from the list to place a value component.", "OK");
                    });
                    break;
                case "Control":
                    CreateAndPlaceControl(x, y);
                    break;
            }
        }

        private void CreateAndPlaceGraph(double x, double y)
        {
            var graphDisplay = new GraphDisplayViewModel
            {
                Title = $"Graph {DisplayGraphs.Count + 1}",
                X = x,
                Y = y
            };

            // Initialize with sample data
            InitializeGraphData(graphDisplay);
            
            // Create UI element and add to canvas
            var graphElement = CreateGraphUIElement(graphDisplay);
            AbsoluteLayout.SetLayoutBounds(graphElement, new Microsoft.Maui.Graphics.Rect(x, y, 300, 200));
            OverlayCanvas.Children.Add(graphElement);
            _placedElements.Add(graphElement);
            
            DisplayGraphs.Add(graphDisplay);
            
            System.Diagnostics.Debug.WriteLine($"[FinalHMI] Placed graph at ({x:F0}, {y:F0})");
        }

        public Border CreateGraphUIElement(GraphDisplayViewModel graphDisplay)
        {
            var border = new Border
            {
                BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb("#2d2d30"),
                Stroke = Microsoft.Maui.Graphics.Color.FromArgb("#555"),
                StrokeThickness = 2,
                Padding = new Thickness(10),
                StrokeShape = new RoundRectangle { CornerRadius = 5 }
            };

            var stackLayout = new VerticalStackLayout();
            
            var titleLabel = new Label
            {
                Text = graphDisplay.Title,
                TextColor = Microsoft.Maui.Graphics.Colors.White,
                FontSize = 14,
                FontAttributes = FontAttributes.Bold,
                HorizontalOptions = LayoutOptions.Center,
                Margin = new Thickness(0, 0, 0, 5)
            };

            if (graphDisplay.ActualGraph != null && graphDisplay.Series != null)
            {
                // Use SkiaSharp view for rendering
                var skiaChart = new CartesianChart
                {
                    // Define your chart properties and binding here
                    
                };

                // Set the initial series
                skiaChart.Series = graphDisplay.Series;

                // Update the chart when the series change
                graphDisplay.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(graphDisplay.Series))
                    {
                        skiaChart.Series = graphDisplay.Series;
                    }
                };

                stackLayout.Children.Add(skiaChart);
            }
            else
            {
                var noDataLabel = new Label
                {
                    Text = "No data available",
                    TextColor = Microsoft.Maui.Graphics.Colors.LightGray,
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions = LayoutOptions.Center
                };

                stackLayout.Children.Add(noDataLabel);
            }

            border.Content = stackLayout;
            return border;
        }

        private void InitializeGraphData(GraphDisplayViewModel graphDisplay)
        {
            // For demonstration, let's add some random data
            var random = new Random();
            for (int i = 0; i < 10; i++)
            {
                graphDisplay.AddDataPoint(DateTime.Now.AddMinutes(-i * 5), random.Next(0, 100));
            }
            
            // Notify that the series has changed
            graphDisplay.OnPropertyChanged(nameof(GraphDisplayViewModel.Series));
        }

        private void OnDataCacheValueChanged(string variableId, float value, DateTime timestamp)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                // Aktualizácia display premenných
                var displayVar = DisplayVariables.FirstOrDefault(v => v.VariableID == variableId);
                if (displayVar != null)
                {
                    displayVar.CurrentValue = value;
                    displayVar.ValueColor = GetValueColor(value);
                }

                var availableVar = AvailableVariables.FirstOrDefault(v => v.VariableID == variableId);
                if (availableVar != null)
                {
                    availableVar.CurrentValue = value;
                }

                // Aktualizácia grafov - grafy sa aktualizujú automaticky cez TemperatureViewModel
                // Len informujeme UI o zmene
                foreach (var graphDisplay in DisplayGraphs)
                {
                    if (graphDisplay.ActualGraph != null)
                    {
                        graphDisplay.OnPropertyChanged(nameof(GraphDisplayViewModel.Series));
                    }
                }
            });
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            
            System.Diagnostics.Debug.WriteLine("[FinalHMI] *** OnAppearing called ***");
            
            // Fallback: pridajte priame event handlery ak commands zlihajú
            AddButtonEventHandlers();
            
            LoadProfileData();
            System.Diagnostics.Debug.WriteLine($"[FinalHMI] Page appeared, ProfileName: {ProfileName}");
        }

        private void AddButtonEventHandlers()
        {
            try
            {
                // Nájdite všetky Button elementy v page
                var buttons = this.GetVisualTreeDescendants().OfType<Button>().ToList();
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Found {buttons.Count} buttons on page");
                
                foreach (var button in buttons)
                {
                    System.Diagnostics.Debug.WriteLine($"[FinalHMI] Found button with text: '{button.Text}'");
                    
                    if (button.Text?.Contains("Back") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[FinalHMI] *** BACK CLICKED VIA EVENT HANDLER ***");
                            await GoBack();
                        };
                    }
                    else if (button.Text?.Contains("Settings") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[FinalHMI] *** SETTINGS CLICKED VIA EVENT HANDLER ***");
                            await ShowSettings();
                        };
                    }
                    else if (button.Text?.Contains("Edit Mode") == true)
                    {
                        button.Clicked += (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[FinalHMI] *** EDIT MODE CLICKED VIA EVENT HANDLER ***");
                            ToggleEditMode();
                        };
                    }
                    else if (button.Text?.Contains("Save Layout") == true)
                    {
                        button.Clicked += async (s, e) => {
                            System.Diagnostics.Debug.WriteLine("[FinalHMI] *** SAVE LAYOUT CLICKED VIA EVENT HANDLER ***");
                            await SaveLayout();
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] ERROR in AddButtonEventHandlers: {ex.Message}");
            }
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();

            // Clean up DataCache subscription
            DataCacheService.ValueChanged -= OnDataCacheValueChanged;
            
            // Dispose ViewModels
            foreach (var vm in _activeViewModels)
            {
                vm.Dispose();
            }
            _activeViewModels.Clear();
        }

        private void CreateAndPlaceControl(double x, double y)
        {
            // Placeholder implementation for the Control Panel component
            var border = new Border
            {
                BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb("#2d2d30"),
                Stroke = Microsoft.Maui.Graphics.Color.FromArgb("#00BFFF"), // DeepSkyBlue border
                StrokeThickness = 2,
                Padding = new Thickness(10),
                StrokeShape = new RoundRectangle { CornerRadius = 5 }
            };

            var label = new Label
            {
                Text = "Control Panel (Not Implemented)",
                TextColor = Microsoft.Maui.Graphics.Colors.White,
                FontSize = 14,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            };

            var stackLayout = new VerticalStackLayout();
            stackLayout.Children.Add(label);
            border.Content = stackLayout;

            AbsoluteLayout.SetLayoutBounds(border, new Microsoft.Maui.Graphics.Rect(x, y, 200, 100));
            OverlayCanvas.Children.Add(border);
            _placedElements.Add(border);

            System.Diagnostics.Debug.WriteLine($"[FinalHMI] Placed control panel at ({x:F0}, {y:F0})");
        }

        private void UpdateTitle()
        {
            Title = $"HMI - {ProfileName}";
        }

        private async Task ShowSettings()
        {
            var settingsPage = new FinalHMISettingsPage(this);
            await Navigation.PushAsync(settingsPage);
        }

        private async Task SaveLayout()
        {
            // TODO: Implement the logic to save the current layout.
            await DisplayAlert("Save Layout", "Layout saving is not implemented yet.", "OK");
        }

        private async Task GoBack()
        {
            // You can customize this navigation logic as needed
            if (Navigation.NavigationStack.Count > 1)
                await Navigation.PopAsync();
            else
            {
                var currentWindow = this.GetParentWindow();
                if (currentWindow?.Page != null)
                    await currentWindow.Page.DisplayAlert("Navigation", "No previous page to go back to.", "OK");
            }
        }

        private void PlaceVariableOnCanvas(HMIVariableViewModel variable, double x, double y)
        {
            // Example implementation: display the variable value at the specified position
            var border = new Border
            {
                BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb("#2d2d30"),
                Stroke = Microsoft.Maui.Graphics.Color.FromArgb("#FFA500"), // Orange border
                StrokeThickness = 2,
                Padding = new Thickness(8),
                StrokeShape = new RoundRectangle { CornerRadius = 5 }
            };

            var label = new Label
            {
                Text = $"{variable.Name}: {variable.CurrentValue} {variable.Unit}",
                TextColor = Microsoft.Maui.Graphics.Colors.White,
                FontSize = 14,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            };

            var stackLayout = new VerticalStackLayout();
            stackLayout.Children.Add(label);
            border.Content = stackLayout;

            AbsoluteLayout.SetLayoutBounds(border, new Microsoft.Maui.Graphics.Rect(x, y, 180, 50));
            OverlayCanvas.Children.Add(border);
            _placedElements.Add(border);

            System.Diagnostics.Debug.WriteLine($"[FinalHMI] Placed variable '{variable.Name}' at ({x:F0}, {y:F0})");
        }

        private Microsoft.Maui.Graphics.Color GetValueColor(float value)
        {
            // Example logic: green for low, yellow for medium, red for high
            if (value < 20)
                return Microsoft.Maui.Graphics.Colors.LimeGreen;
            else if (value < 30)
                return Microsoft.Maui.Graphics.Colors.Gold;
            else
                return Microsoft.Maui.Graphics.Colors.Red;
        }

        private void LoadProfileData()
        {
            System.Diagnostics.Debug.WriteLine($"[FinalHMI] Loading profile data for: {ProfileName}");
            
            // First, ensure ProfileManager has loaded profiles
            ProfileManager.LoadProfiles();
            
            // Clear existing data
            AvailableVariables.Clear();
            foreach (var vm in _activeViewModels)
            {
                vm.Dispose();
            }
            _activeViewModels.Clear();
            
            // Get the actual profile from ProfileManager
            var profile = ProfileManager.GetProfile(ProfileName);
            if (profile != null)
            {
                // Cast to the correct Profile type to resolve ambiguity
                var correctProfile = profile as HMI_TemperatureControl.Profile;
                if (correctProfile?.PLCs != null)
                {
                    System.Diagnostics.Debug.WriteLine($"[FinalHMI] Loading profile '{ProfileName}' with {correctProfile.PLCs.Count} PLCs");

                    // Process variables like in HMIPage
                    foreach (var plc in correctProfile.PLCs)
                    {
                        foreach (var variable in plc.Variables)
                        {
                            // Ensure registers are parsed
                            variable.Registers = variable.RegisterList
                                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                                .Select(s => ushort.TryParse(s.Trim(), out var val) ? val : (ushort)0)
                                .ToList();

                            // Ensure ID is set
                            if (string.IsNullOrWhiteSpace(variable.ID))
                            {
                                variable.ID = variable.Name.Replace(" ", "_") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                            }

                            var hmiVar = new HMIVariableViewModel
                            {
                                Name = variable.Name,
                                Unit = variable.Unit,
                                Color = PLCConfig.GetVariableColor(variable),
                                CurrentValue = 0, // Will be updated from cache
                                VariableID = variable.ID // Store the variable ID for DataCache lookup
                            };
                            
                            // Get current value from DataCache if available
                            if (DataCacheService.TryGetValue(variable.ID, out float currentValue))
                            {
                                hmiVar.CurrentValue = currentValue;
                            }
                            
                            AvailableVariables.Add(hmiVar);
                        }
                    }

                    // Start TemperatureViewModels for data polling (like in HMIPage)
                    for (int i = 0; i < correctProfile.PLCs.Count; i++)
                    {
                        var plcConfig = correctProfile.PLCs[i];
                        System.Diagnostics.Debug.WriteLine($"[FinalHMI] Starting TemperatureViewModel for PLC {plcConfig.Name}");
                        var vm = new TemperatureViewModel(plcConfig, i);
                        _activeViewModels.Add(vm);
                    }

                    System.Diagnostics.Debug.WriteLine($"[FinalHMI] Profile loaded: {AvailableVariables.Count} variables, {_activeViewModels.Count} PLCs");
                    
                    // Update connection status
                    ConnectionStatus = _activeViewModels.Any() ? "Connected" : "No PLCs";
                    ConnectionStatusColor = _activeViewModels.Any() ? Microsoft.Maui.Graphics.Colors.Green : Microsoft.Maui.Graphics.Colors.Orange;
                }
            }
            else
            {
                // Fallback: Create some demo variables if profile not found
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Profile '{ProfileName}' not found, using demo data");
                for (int i = 1; i <= 5; i++)
                {
                    AvailableVariables.Add(new HMIVariableViewModel
                    {
                        Name = $"Demo Variable {i}",
                        Unit = i <= 2 ? "°C" : (i <= 4 ? "%" : "bar"),
                        Color = SkiaSharp.SKColors.Yellow,
                        CurrentValue = 20 + i * 5,
                        VariableID = $"demo_var_{i}"
                    });
                }
                
                ConnectionStatus = "Demo Mode";
                ConnectionStatusColor = Microsoft.Maui.Graphics.Colors.Orange;
            }
        }

        // Add this method to allow settings page to add graphs to canvas
        public void AddGraphToCanvas(Border graphElement, GraphDisplayViewModel graphDisplay)
        {
            OverlayCanvas.Children.Add(graphElement);
            DisplayGraphs.Add(graphDisplay);
            _placedElements.Add(graphElement);
        }

        // Add this method to allow settings page to clear canvas
        public void ClearCanvas()
        {
            OverlayCanvas.Children.Clear();
            DisplayVariables.Clear();
            DisplayGraphs.Clear();
            _placedElements.Clear();
        }

        // Add this method to allow settings page to refresh profile data
        public void RefreshProfileData()
        {
            LoadProfileData();
        }

        // Add this method to handle the SelectionChanged event
        private void OnVariableSelected(object sender, SelectionChangedEventArgs e)
        {
            if (!IsEditMode) return;
            
            var selectedVariable = e.CurrentSelection.FirstOrDefault() as HMIVariableViewModel;
            if (selectedVariable != null)
            {
                _selectedComponent = selectedVariable;
                System.Diagnostics.Debug.WriteLine($"[FinalHMI] Variable selected: {selectedVariable.Name}");
                
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    await DisplayAlert("Variable Selected", 
                        $"Selected: {selectedVariable.Name} ({selectedVariable.Unit})\nNow tap on the canvas to place it.", "OK");
                });
            }
        }
    }
}