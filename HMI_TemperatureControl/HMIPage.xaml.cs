using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.Maui.Storage;
using System.IO;
using System;
using System.Threading.Tasks;
using System.Text;
using System.Text.Json;
using Path = System.IO.Path;



namespace HMI_TemperatureControl
{
    [QueryProperty(nameof(ProfileName), "profile")]
    public partial class HMIPage : ContentPage, INotifyPropertyChanged
    {
        private string profileName = string.Empty;
        private string? schemaImageSource;

        public ObservableCollection<HMIVariableViewModel> AvailableVariables { get; set; } = new();
        public ObservableCollection<PlacedVariable> PlacedVariables { get; set; } = new();

        private HMIVariableViewModel? selectedVariable = null;

        public HMIPage()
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

        private void LoadProfile(string name)
        {
            // Example: fake data for demo, replace with your loading logic if needed
            AvailableVariables.Clear();

            for (int i = 1; i <= 5; i++)
            {
                AvailableVariables.Add(new HMIVariableViewModel
                {
                    Name = $"Var {i}",
                    Unit = "C",
                    Color = SkiaSharp.SKColors.Yellow,
                    CurrentValue = 25 + i
                });
            }

            foreach (var pv in PlacedVariables)
                SchemaCanvas.Children.Remove(pv.View);
            PlacedVariables.Clear();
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

            var panGesture = new PanGestureRecognizer();
            panGesture.PanUpdated += (s, e) => OnVariablePan(s, e, variableView);
            variableView.GestureRecognizers.Add(panGesture);

            var pinchGesture = new PinchGestureRecognizer();
            pinchGesture.PinchUpdated += (s, e) => OnVariablePinch(s, e, variableView);
            variableView.GestureRecognizers.Add(pinchGesture);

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
        }

        private void OnVariablePan(object sender, PanUpdatedEventArgs e, Border variableView)
        {
            if (e.StatusType == GestureStatus.Running)
            {
                var bounds = AbsoluteLayout.GetLayoutBounds(variableView);
                var newX = bounds.X + e.TotalX;
                var newY = bounds.Y + e.TotalY;

                newX = Math.Max(0, Math.Min(newX, SchemaCanvas.Width - variableView.Width));
                newY = Math.Max(0, Math.Min(newY, SchemaCanvas.Height - variableView.Height));

                AbsoluteLayout.SetLayoutBounds(variableView, new Rect(newX, newY, bounds.Width, bounds.Height));

                var placedVar = PlacedVariables.FirstOrDefault(pv => pv.View == variableView);
                if (placedVar != null)
                {
                    placedVar.X = newX;
                    placedVar.Y = newY;
                }
            }
        }

        private void OnVariablePinch(object sender, PinchGestureUpdatedEventArgs e, Border variableView)
        {
            if (e.Status == GestureStatus.Running)
            {
                var scale = Math.Max(0.5, Math.Min(3.0, e.Scale));
                variableView.Scale = scale;

                var placedVar = PlacedVariables.FirstOrDefault(pv => pv.View == variableView);
                if (placedVar != null)
                {
                    placedVar.Scale = scale;
                }
            }
        }

        private async void OnLoadSchemaClicked(object sender, EventArgs e)
        {
            try
            {
                var result = await FilePicker.Default.PickAsync(new PickOptions
                {
                    PickerTitle = "Select schema image",
                    FileTypes = FilePickerFileType.Images
                });

                if (result != null)
                {
                    var localFilePath = Path.Combine(FileSystem.AppDataDirectory, "schema_" + result.FileName);

                    using var sourceStream = await result.OpenReadAsync();
                    using var localStream = File.Create(localFilePath);
                    await sourceStream.CopyToAsync(localStream);

                    SchemaImageSource = localFilePath;
                    await DisplayAlert("Success", "Schema image loaded.", "OK");
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to load schema: {ex.Message}", "OK");
            }
        }

        private async void OnBackClicked(object sender, EventArgs e)
        {
            await Shell.Current.GoToAsync("//MainPage");
        }

        private async void OnSaveLayoutClicked(object sender, EventArgs e)
        {
            try
            {
                var layout = new SavedLayout
                {
                    ProfileName = ProfileName,
                    SchemaImagePath = SchemaImageSource,
                    PlacedVariables = PlacedVariables.Select(pv => new SavedPlacedVariable
                    {
                        VariableName = pv.Variable.Name,
                        X = pv.X,
                        Y = pv.Y,
                        Scale = pv.Scale
                    }).ToList()
                };

                var json = JsonSerializer.Serialize(layout, new JsonSerializerOptions { WriteIndented = true });
                var filePath = Path.Combine(FileSystem.AppDataDirectory, $"hmi_layout_{ProfileName}.json");
                await File.WriteAllTextAsync(filePath, json, Encoding.UTF8);

                await DisplayAlert("Success", "Layout saved.", "OK");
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
                var filePath = Path.Combine(FileSystem.AppDataDirectory, $"hmi_layout_{ProfileName}.json");
                if (!File.Exists(filePath))
                {
                    await DisplayAlert("Info", "No layout found.", "OK");
                    return;
                }

                var json = await File.ReadAllTextAsync(filePath, Encoding.UTF8);
                var layout = JsonSerializer.Deserialize<SavedLayout>(json);

                if (layout != null)
                {
                    SchemaImageSource = layout.SchemaImagePath;

                    foreach (var pv in PlacedVariables)
                        SchemaCanvas.Children.Remove(pv.View);
                    PlacedVariables.Clear();

                    foreach (var savedVar in layout.PlacedVariables)
                    {
                        var variable = AvailableVariables.FirstOrDefault(v => v.Name == savedVar.VariableName);
                        if (variable != null)
                        {
                            PlaceVariableOnCanvas(variable, savedVar.X, savedVar.Y);
                            var placedVar = PlacedVariables.LastOrDefault();
                            if (placedVar != null)
                            {
                                placedVar.Scale = savedVar.Scale;
                                placedVar.View.Scale = savedVar.Scale;
                            }
                        }
                    }

                    await DisplayAlert("Success", "Layout loaded.", "OK");
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Error", $"Failed to load layout: {ex.Message}", "OK");
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class HMIVariableViewModel : INotifyPropertyChanged
    {
        public string Name { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public SkiaSharp.SKColor Color { get; set; }
        private float currentValue;
        public float CurrentValue
        {
            get => currentValue;
            set
            {
                currentValue = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class PlacedVariable
    {
        public HMIVariableViewModel Variable { get; set; } = new();
        public double X { get; set; }
        public double Y { get; set; }
        public double Scale { get; set; } = 1.0;
        public Border View { get; set; } = new();
    }

    public class SavedLayout
    {
        public string ProfileName { get; set; } = string.Empty;
        public string? SchemaImagePath { get; set; }
        public List<SavedPlacedVariable> PlacedVariables { get; set; } = new();
    }

    public class SavedPlacedVariable
    {
        public string VariableName { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
        public double Scale { get; set; } = 1.0;
    }
}
