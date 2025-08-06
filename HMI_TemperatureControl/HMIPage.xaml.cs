using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.Maui.Storage;
using System.IO;
using System;
using System.Threading.Tasks;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Collections.Generic;
using Path = System.IO.Path;
#if WINDOWS
using Microsoft.UI.Xaml.Input; // Add this at the top if not present
#endif

namespace HMI_TemperatureControl
{
    // HMIVariableViewModel class definition
    public class HMIVariableViewModel : INotifyPropertyChanged
    {
        private float _currentValue;
        
        public string Name { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public SkiaSharp.SKColor Color { get; set; }
        public string VariableID { get; set; } = string.Empty;
        
        public float CurrentValue
        {
            get => _currentValue;
            set
            {
                _currentValue = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        
        protected virtual void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // PlacedVariable class definition
    public class PlacedVariable
    {
        public HMIVariableViewModel Variable { get; set; } = null!;
        public double X { get; set; }
        public double Y { get; set; }
        public double Scale { get; set; } = 1.0;
        public View View { get; set; } = null!;
    }

    [QueryProperty(nameof(ProfileName), "profile")]
    public partial class HMIPage : ContentPage
    {
        private string profileName = string.Empty;
        private string? schemaImageSource;
        private Timer? _updateTimer;
        private readonly Random _random = new Random();
        private readonly List<TemperatureViewModel> _activeViewModels = new(); // Track active ViewModels

        public ObservableCollection<HMIVariableViewModel> AvailableVariables { get; set; } = new();
        public ObservableCollection<PlacedVariable> PlacedVariables { get; set; } = new();

        private HMIVariableViewModel? selectedVariable = null;

        public HMIPage()
        {
            InitializeComponent();
            BindingContext = this;
            
            // Subscribe to DataCache updates globally
            DataCacheService.ValueChanged += OnDataCacheValueChanged;
            
            // Start a timer for demo data updates (if no real PLC connection)
            StartDemoDataTimer();
        }

        public string ProfileName
        {
            get => profileName;
            set
            {
                profileName = value;
                OnPropertyChanged();
                if (!string.IsNullOrEmpty(profileName))
                {
                    LoadProfile(profileName);
                }
            }
        }

        public string? SchemaImageSource
        {
            get => schemaImageSource;
            set
            {
                schemaImageSource = value;
                OnPropertyChanged();
            }
        }

        private void StartDemoDataTimer()
        {
            // Create a timer that updates demo variables every second
            _updateTimer = new Timer(UpdateDemoData, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        }

        private void UpdateDemoData(object? state)
        {
            // This method simulates PLC data updates for demo variables
            MainThread.BeginInvokeOnMainThread(() =>
            {
                foreach (var variable in AvailableVariables.Where(v => v.VariableID.StartsWith("demo_var_")))
                {
                    // Simulate temperature fluctuations
                    var baseValue = 20f + int.Parse(variable.VariableID.Split('_').Last());
                    var fluctuation = (float)(_random.NextDouble() * 4 - 2); // ±2 degrees
                    var newValue = baseValue + fluctuation;
                    
                    // Update via DataCache to trigger proper events
                    DataCacheService.UpdateValue(variable.VariableID, newValue);
                }
            });
        }

        private void LoadProfile(string name)
        {
            AvailableVariables.Clear();
            
            // Clean up existing ViewModels
            foreach (var vm in _activeViewModels)
            {
                vm.Dispose();
            }
            _activeViewModels.Clear();
            
            // Get the actual profile from ProfileManager
            var profile = ProfileManager.GetProfile(name);
            if (profile != null)
            {
                System.Diagnostics.Debug.WriteLine($"[HMI] Loading profile '{name}' with {profile.PLCs.Count} PLCs");

                // Process variables like in MainPage
                foreach (var plc in profile.PLCs)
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

                // Start TemperatureViewModels for data polling (like in MainPage)
                for (int i = 0; i < profile.PLCs.Count; i++)
                {
                    var plcConfig = profile.PLCs[i];
                    System.Diagnostics.Debug.WriteLine($"[HMI] Starting TemperatureViewModel for PLC {plcConfig.IP}");
                    var vm = new TemperatureViewModel(plcConfig, i);
                    _activeViewModels.Add(vm);
                }

                System.Diagnostics.Debug.WriteLine($"[HMI] Profile loaded: {AvailableVariables.Count} variables, {_activeViewModels.Count} PLCs");
            }
            else
            {
                // Fallback: Create some demo variables if profile not found
                System.Diagnostics.Debug.WriteLine($"[HMI] Profile '{name}' not found, using demo data");
                for (int i = 1; i <= 3; i++)
                {
                    AvailableVariables.Add(new HMIVariableViewModel
                    {
                        Name = $"Demo Var {i}",
                        Unit = "°C",
                        Color = SkiaSharp.SKColors.Yellow,
                        CurrentValue = 20 + i,
                        VariableID = $"demo_var_{i}"
                    });
                }
            }

            // Clear existing placed variables
            foreach (var pv in PlacedVariables)
                SchemaCanvas.Children.Remove(pv.View);
            PlacedVariables.Clear();
        }

        private void OnDataCacheValueChanged(string variableId, float value, DateTime timestamp)
        {
            // Update all HMI variables that match this variableId
            MainThread.BeginInvokeOnMainThread(() =>
            {
                System.Diagnostics.Debug.WriteLine($"[HMI] DataCache update received: {variableId} = {value:F2} at {timestamp:HH:mm:ss}");

                // Update available variables
                var availableVar = AvailableVariables.FirstOrDefault(v => v.VariableID == variableId);
                if (availableVar != null)
                {
                    var oldValue = availableVar.CurrentValue;
                    availableVar.CurrentValue = value;
                    System.Diagnostics.Debug.WriteLine($"[HMI] Updated available variable {availableVar.Name}: {oldValue:F2} -> {value:F2}");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"[HMI] No available variable found for ID: {variableId}");
                }

                // Update placed variables
                var placedVar = PlacedVariables.FirstOrDefault(pv => pv.Variable.VariableID == variableId);
                if (placedVar != null)
                {
                    var oldValue = placedVar.Variable.CurrentValue;
                    placedVar.Variable.CurrentValue = value;
                    System.Diagnostics.Debug.WriteLine($"[HMI] Updated placed variable {placedVar.Variable.Name}: {oldValue:F2} -> {value:F2}");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"[HMI] No placed variable found for ID: {variableId}");
                }
            });
        }

        private void OnVariableSelected(object sender, SelectionChangedEventArgs e)
        {
            selectedVariable = e.CurrentSelection.FirstOrDefault() as HMIVariableViewModel;
        }

        private void OnCanvasTapped(object sender, TappedEventArgs e)
        {
            if (selectedVariable == null) return;

            var point = e.GetPosition(SchemaCanvas);
            if (point.HasValue)
            {
                PlaceVariableOnCanvas(selectedVariable, point.Value.X, point.Value.Y);
            }

            selectedVariable = null;
            VariableList.SelectedItem = null;
        }

        private void PlaceVariableOnCanvas(HMIVariableViewModel variable, double x, double y)
        {
            var variableView = new Border
            {
                BackgroundColor = Colors.Black.WithAlpha(0.8f),
                Stroke = variable.Color.ToMauiColor(),
                StrokeThickness = 2,
                Padding = new Thickness(8),
                StrokeShape = new RoundRectangle { CornerRadius = 5 }
            };

            var stackLayout = new VerticalStackLayout
            {
                Spacing = 2
            };

            var nameLabel = new Label
            {
                Text = variable.Name,
                TextColor = Colors.White,
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                HorizontalOptions = LayoutOptions.Center
            };

            var valueLabel = new Label
            {
                Text = $"{variable.CurrentValue:F1}",
                TextColor = variable.Color.ToMauiColor(),
                FontSize = 16,
                FontAttributes = FontAttributes.Bold,
                HorizontalOptions = LayoutOptions.Center
            };

            variable.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(HMIVariableViewModel.CurrentValue))
                    valueLabel.Text = $"{variable.CurrentValue:F1}";
            };

            var unitLabel = new Label
            {
                Text = variable.Unit,
                TextColor = Colors.Gray,
                FontSize = 10,
                HorizontalOptions = LayoutOptions.Center
            };

            stackLayout.Children.Add(nameLabel);
            stackLayout.Children.Add(valueLabel);
            stackLayout.Children.Add(unitLabel);
            variableView.Content = stackLayout;

            // Add gestures for manipulation and removal
            var panGesture = new PanGestureRecognizer();
            panGesture.PanUpdated += (s, e) => OnVariablePan(s, e, variableView);
            variableView.GestureRecognizers.Add(panGesture);

            var pinchGesture = new PinchGestureRecognizer();
            pinchGesture.PinchUpdated += (s, e) => OnVariablePinch(s, e, variableView);
            variableView.GestureRecognizers.Add(pinchGesture);

            // Add double-tap gesture for removal
            var doubleTapGesture = new TapGestureRecognizer
            {
                NumberOfTapsRequired = 2
            };
            doubleTapGesture.Tapped += (s, e) => OnVariableDoubleClicked(s, e, variableView);
            variableView.GestureRecognizers.Add(doubleTapGesture);

            // Enhanced context menu for desktop - right-click support
            var rightClickGesture = new TapGestureRecognizer();
            rightClickGesture.Tapped += async (s, e) => await ShowVariableContextMenu(variableView);
            variableView.GestureRecognizers.Add(rightClickGesture);

#if WINDOWS
            // Add pointer events for Windows desktop
            variableView.HandlerChanged += (s, e) =>
            {
                if (variableView.Handler?.PlatformView is Microsoft.UI.Xaml.FrameworkElement platformView)
                {
                    platformView.PointerWheelChanged += (sender, args) =>
                    {
                        // Use args.MouseWheelDelta property is not available.
                        // Instead, use args.GetCurrentPoint and check Properties.MouseWheelDelta
                        var pointerPoint = args.GetCurrentPoint(platformView);
                        var delta = pointerPoint.Properties.MouseWheelDelta;
                        var isCtrlPressed = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

                        if (isCtrlPressed)
                        {
                            OnVariableMouseWheelResize(variableView, delta);
                            args.Handled = true;
                        }
                    };
                }
            };
#endif

            AbsoluteLayout.SetLayoutBounds(variableView, new Rect(x, y, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
            SchemaCanvas.Children.Add(variableView);

            var placedVar = new PlacedVariable
            {
                Variable = variable,
                X = x,
                Y = y,
                Scale = 1.0,
                View = variableView
            };
            PlacedVariables.Add(placedVar);

            System.Diagnostics.Debug.WriteLine($"[HMI] Placed variable '{variable.Name}' at ({x:F0}, {y:F0})");
        }

        private async void OnVariableDoubleClicked(object? sender, TappedEventArgs e, Border variableView)
        {
            System.Diagnostics.Debug.WriteLine("[HMI] Variable double-clicked for removal");
            await RemoveVariableFromCanvas(variableView);
        }

        private async Task ShowVariableContextMenu(Border variableView)
        {
            var placedVar = PlacedVariables.FirstOrDefault(pv => pv.View == variableView);
            if (placedVar == null) return;

            var action = await DisplayActionSheet(
                $"Variable: {placedVar.Variable.Name}",
                "Cancel",
                null,
                "Remove from Schema",
                "Reset Position",
                "Reset Size"
            );

            switch (action)
            {
                case "Remove from Schema":
                    await RemoveVariableFromCanvas(variableView);
                    break;
                case "Reset Position":
                    ResetVariablePosition(variableView);
                    break;
                case "Reset Size":
                    ResetVariableSize(variableView);
                    break;
            }
        }

        private async Task RemoveVariableFromCanvas(Border variableView)
        {
            var placedVar = PlacedVariables.FirstOrDefault(pv => pv.View == variableView);
            if (placedVar == null) return;

            var confirmRemove = await DisplayAlert(
                "Remove Variable",
                $"Remove '{placedVar.Variable.Name}' from the schema?",
                "Remove",
                "Cancel"
            );

            if (confirmRemove)
            {
                // Remove from visual canvas
                SchemaCanvas.Children.Remove(variableView);
                
                // Remove from placed variables collection
                PlacedVariables.Remove(placedVar);
                
                System.Diagnostics.Debug.WriteLine($"[HMI] Removed variable '{placedVar.Variable.Name}' from schema");
                
                // Show confirmation
                await DisplayAlert("Variable Removed", $"'{placedVar.Variable.Name}' has been removed from the schema.", "OK");
            }
        }

        private void ResetVariablePosition(Border variableView)
        {
            var placedVar = PlacedVariables.FirstOrDefault(pv => pv.View == variableView);
            if (placedVar == null) return;

            // Reset to center of canvas
            var centerX = SchemaCanvas.Width / 2 - 50; // Approximate half width of variable view
            var centerY = SchemaCanvas.Height / 2 - 30; // Approximate half height of variable view

            AbsoluteLayout.SetLayoutBounds(variableView, new Rect(centerX, centerY, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
            
            placedVar.X = centerX;
            placedVar.Y = centerY;

            System.Diagnostics.Debug.WriteLine($"[HMI] Reset position for '{placedVar.Variable.Name}' to center");
        }

        private void ResetVariableSize(Border variableView)
        {
            var placedVar = PlacedVariables.FirstOrDefault(pv => pv.View == variableView);
            if (placedVar == null) return;

            // Reset scale to original size
            variableView.Scale = 1.0;
            placedVar.Scale = 1.0;

            System.Diagnostics.Debug.WriteLine($"[HMI] Reset size for '{placedVar.Variable.Name}' to original scale");
        }

        // New method to remove all variables from canvas
        private async void OnClearAllVariables()
        {
            if (PlacedVariables.Count == 0)
            {
                await DisplayAlert("No Variables", "There are no variables placed on the schema to clear.", "OK");
                return;
            }

            var confirmClear = await DisplayAlert(
                "Clear All Variables",
                $"Remove all {PlacedVariables.Count} variables from the schema?",
                "Clear All",
                "Cancel"
            );

            if (confirmClear)
            {
                // Remove all views from canvas
                foreach (var placedVar in PlacedVariables.ToList())
                {
                    SchemaCanvas.Children.Remove(placedVar.View);
                }
                
                // Clear the collection
                PlacedVariables.Clear();
                
                System.Diagnostics.Debug.WriteLine("[HMI] Cleared all variables from schema");
                
                // Show confirmation
                await DisplayAlert("Variables Cleared", "All variables have been removed from the schema.", "OK");
            }
        }

        // Missing event handlers for gestures
        private void OnVariablePan(object? sender, PanUpdatedEventArgs e, Border variableView)
        {
            var placedVar = PlacedVariables.FirstOrDefault(pv => pv.View == variableView);
            if (placedVar == null) return;

            switch (e.StatusType)
            {
                case GestureStatus.Running:
                    // Update position during pan
                    var newX = placedVar.X + e.TotalX;
                    var newY = placedVar.Y + e.TotalY;
                    
                    // Keep within canvas bounds
                    newX = Math.Max(0, Math.Min(newX, SchemaCanvas.Width - variableView.Width));
                    newY = Math.Max(0, Math.Min(newY, SchemaCanvas.Height - variableView.Height));
                    
                    AbsoluteLayout.SetLayoutBounds(variableView, new Rect(newX, newY, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
                    break;
                    
                case GestureStatus.Completed:
                    // Update stored position
                    var bounds = AbsoluteLayout.GetLayoutBounds(variableView);
                    placedVar.X = bounds.X;
                    placedVar.Y = bounds.Y;
                    System.Diagnostics.Debug.WriteLine($"[HMI] Moved variable '{placedVar.Variable.Name}' to ({placedVar.X:F0}, {placedVar.Y:F0})");
                    break;
            }
        }

        private void OnVariablePinch(object? sender, PinchGestureUpdatedEventArgs e, Border variableView)
        {
            var placedVar = PlacedVariables.FirstOrDefault(pv => pv.View == variableView);
            if (placedVar == null) return;

            switch (e.Status)
            {
                case GestureStatus.Running:
                    // Apply scale transformation
                    var newScale = Math.Max(0.5, Math.Min(3.0, placedVar.Scale * e.Scale));
                    variableView.Scale = newScale;
                    break;
                    
                case GestureStatus.Completed:
                    // Store the final scale
                    placedVar.Scale = variableView.Scale;
                    System.Diagnostics.Debug.WriteLine($"[HMI] Scaled variable '{placedVar.Variable.Name}' to {placedVar.Scale:F2}");
                    break;
            }
        }

        // Clean up resources when page is disposed
        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            
            // Stop timer
            _updateTimer?.Dispose();
            _updateTimer = null;
            
            // Unsubscribe from DataCache events
            DataCacheService.ValueChanged -= OnDataCacheValueChanged;
            
            // Clean up ViewModels
            foreach (var vm in _activeViewModels)
            {
                vm.Dispose();
            }
            _activeViewModels.Clear();
            
            System.Diagnostics.Debug.WriteLine("[HMI] HMIPage disposed and cleaned up");
        }

        // Add this method to handle the Back button click event
        private async void OnBackClicked(object sender, EventArgs e)
        {
            try
            {
                await Navigation.PopAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Navigation Error", $"Could not navigate back: {ex.Message}", "OK");
            }
        }

        // Add this method to your HMIPage.xaml.cs code-behind file

        private async void OnLoadSchemaClicked(object sender, EventArgs e)
        {
            try
            {
                // Use MAUI file picker to select schema image
                var customFileType = new FilePickerFileType(
                    new Dictionary<DevicePlatform, IEnumerable<string>>
                    {
                        { DevicePlatform.iOS, new[] { "public.image" } },
                        { DevicePlatform.Android, new[] { "image/*" } },
                        { DevicePlatform.WinUI, new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif" } },
                        { DevicePlatform.macOS, new[] { "png", "jpg", "jpeg", "bmp", "gif" } }
                    });

                var options = new PickOptions()
                {
                    PickerTitle = "Select Schema Image",
                    FileTypes = customFileType,
                };

                var result = await FilePicker.Default.PickAsync(options);
                if (result != null)
                {
                    // Set the schema image source
                    SchemaImageSource = result.FullPath;
                    
                    System.Diagnostics.Debug.WriteLine($"[HMI] Schema loaded: {result.FullPath}");
                    await DisplayAlert("Schema Loaded", $"Schema image loaded: {result.FileName}", "OK");
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to load schema: {ex.Message}", "OK");
            }
        }

        private async void OnSaveLayoutClicked(object sender, EventArgs e)
        {
            try
            {
                if (PlacedVariables.Count == 0)
                {
                    await DisplayAlert("No Layout", "There are no variables placed to save.", "OK");
                    return;
                }

                // Create layout data to save
                var layoutData = new
                {
                    ProfileName = this.ProfileName,
                    SchemaImageSource = this.SchemaImageSource,
                    PlacedVariables = PlacedVariables.Select(pv => new
                    {
                        VariableID = pv.Variable.VariableID,
                        VariableName = pv.Variable.Name,
                        X = pv.X,
                        Y = pv.Y,
                        Scale = pv.Scale
                    }).ToList()
                };

                var json = JsonSerializer.Serialize(layoutData, new JsonSerializerOptions { WriteIndented = true });
                
                // Use file save picker
                var fileName = $"HMI_Layout_{ProfileName}_{DateTime.Now:yyyyMMdd_HHmmss}.json";
                var customFileType = new FilePickerFileType(
                    new Dictionary<DevicePlatform, IEnumerable<string>>
                    {
                        { DevicePlatform.iOS, new[] { "public.json" } },
                        { DevicePlatform.Android, new[] { "application/json" } },
                        { DevicePlatform.WinUI, new[] { ".json" } },
                        { DevicePlatform.macOS, new[] { "json" } }
                    });

                var options = new PickOptions()
                {
                    PickerTitle = "Save Layout As",
                    FileTypes = customFileType,
                };

                // For now, save to app data directory (file picker save not directly supported in MAUI)
                var documentsPath = FileSystem.AppDataDirectory;
                var filePath = Path.Combine(documentsPath, fileName);
                
                await File.WriteAllTextAsync(filePath, json);
                
                System.Diagnostics.Debug.WriteLine($"[HMI] Layout saved: {filePath}");
                await DisplayAlert("Layout Saved", $"Layout saved to: {fileName}", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to save layout: {ex.Message}", "OK");
            }
        }

        private async void OnLoadLayoutClicked(object sender, EventArgs e)
        {
            try
            {
                // Use file picker to select layout file
                var customFileType = new FilePickerFileType(
                    new Dictionary<DevicePlatform, IEnumerable<string>>
                    {
                        { DevicePlatform.iOS, new[] { "public.json" } },
                        { DevicePlatform.Android, new[] { "application/json" } },
                        { DevicePlatform.WinUI, new[] { ".json" } },
                        { DevicePlatform.macOS, new[] { "json" } }
                    });

                var options = new PickOptions()
                {
                    PickerTitle = "Select Layout File",
                    FileTypes = customFileType,
                };

                var result = await FilePicker.Default.PickAsync(options);
                if (result != null)
                {
                    var json = await File.ReadAllTextAsync(result.FullPath);
                    var layoutData = JsonSerializer.Deserialize<JsonElement>(json);

                    // Clear existing layout
                    foreach (var pv in PlacedVariables.ToList())
                    {
                        SchemaCanvas.Children.Remove(pv.View);
                    }
                    PlacedVariables.Clear();

                    // Load schema image if specified
                    if (layoutData.TryGetProperty("SchemaImageSource", out var schemaPath) && 
                        !string.IsNullOrEmpty(schemaPath.GetString()))
                    {
                        SchemaImageSource = schemaPath.GetString();
                    }

                    // Load placed variables
                    if (layoutData.TryGetProperty("PlacedVariables", out var placedVarsArray))
                    {
                        foreach (var placedVarElement in placedVarsArray.EnumerateArray())
                        {
                            var variableId = placedVarElement.GetProperty("VariableID").GetString();
                            var x = placedVarElement.GetProperty("X").GetDouble();
                            var y = placedVarElement.GetProperty("Y").GetDouble();
                            var scale = placedVarElement.GetProperty("Scale").GetDouble();

                            // Find the corresponding variable in AvailableVariables
                            var variable = AvailableVariables.FirstOrDefault(v => v.VariableID == variableId);
                            if (variable != null)
                            {
                                PlaceVariableOnCanvas(variable, x, y);
                                
                                // Apply scale
                                var placedVar = PlacedVariables.LastOrDefault();
                                if (placedVar != null)
                                {
                                    placedVar.Scale = scale;
                                    placedVar.View.Scale = scale;
                                }
                            }
                        }
                    }

                    System.Diagnostics.Debug.WriteLine($"[HMI] Layout loaded: {result.FileName}");
                    await DisplayAlert("Layout Loaded", $"Layout loaded: {result.FileName}\nVariables placed: {PlacedVariables.Count}", "OK");
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to load layout: {ex.Message}", "OK");
            }
        }

        private async void OnClearAllVariables(object sender, EventArgs e)
        {
            if (PlacedVariables.Count == 0)
            {
                await DisplayAlert("No Variables", "There are no variables placed on the schema to clear.", "OK");
                return;
            }

            var confirmClear = await DisplayAlert(
                "Clear All Variables",
                $"Remove all {PlacedVariables.Count} variables from the schema?",
                "Clear All",
                "Cancel"
            );

            if (confirmClear)
            {
                // Remove all views from canvas
                foreach (var placedVar in PlacedVariables.ToList())
                {
                    SchemaCanvas.Children.Remove(placedVar.View);
                }


                // Clear the collection
                PlacedVariables.Clear();

                System.Diagnostics.Debug.WriteLine("[HMI] Cleared all variables from schema");

                // Show confirmation
                await DisplayAlert("Variables Cleared", "All variables have been removed from the schema.", "OK");
            }
        }

#if WINDOWS
        private void OnVariableMouseWheelResize(Border variableView, int delta)
        {
            var placedVar = PlacedVariables.FirstOrDefault(pv => pv.View == variableView);
            if (placedVar == null) return;

            // Calculate scale change based on wheel delta
            var scaleChange = delta > 0 ? 0.1 : -0.1;
            var newScale = Math.Max(0.5, Math.Min(3.0, placedVar.Scale + scaleChange));
            
            // Apply the new scale
            variableView.Scale = newScale;
            placedVar.Scale = newScale;
            
            System.Diagnostics.Debug.WriteLine($"[HMI] Mouse wheel resized variable '{placedVar.Variable.Name}' to {placedVar.Scale:F2}");
        }
#endif
    }
}
