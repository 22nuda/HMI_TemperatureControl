using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes; // Pre RoundRectangle
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.Maui.Storage;
using System.Text.Json;
using System.IO;
using System;
using System.Threading.Tasks;
using System.Text; // Pre Encoding.UTF8

namespace HMI_TemperatureControl
{
    [QueryProperty(nameof(ProfileName), "profile")]
    public partial class HMIPage : ContentPage, INotifyPropertyChanged
    {
        private string profileName = string.Empty;
        private Profile? currentProfile;
        private string? schemaImageSource;

        public ObservableCollection<HMIVariableViewModel> AvailableVariables { get; set; } = new();
        public ObservableCollection<PlacedVariable> PlacedVariables { get; set; } = new();

        private Random random = new Random();

        public HMIPage()
        {
            InitializeComponent();
            BindingContext = this;
            SetupCanvasDropGesture();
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
            currentProfile = ProfileManager.GetProfile(name);
            if (currentProfile == null) return;

            AvailableVariables.Clear();

            // Nacitanie vsetkych premennych z profilu
            foreach (var plc in currentProfile.PLCs)
            {
                foreach (var variable in plc.Variables)
                {
                    var vmVariable = new HMIVariableViewModel
                    {
                        Variable = variable,
                        PLCConfig = plc,
                        Name = variable.Name,
                        Unit = variable.Unit,
                        Color = PLCConfig.GetVariableColor(variable),
                        CurrentValue = random.Next(200, 800) / 10.0f // Simulovane hodnoty
                    };
                    AvailableVariables.Add(vmVariable);
                }
            }
        }

        private void SetupCanvasDropGesture()
        {
            // Drop gesture pre canvas
            var canvasDropGesture = new DropGestureRecognizer();
            canvasDropGesture.Drop += OnCanvasDrop;
            canvasDropGesture.AllowDrop = true;
            SchemaCanvas.GestureRecognizers.Add(canvasDropGesture);
        }

        private void OnVariableDragStarting(object sender, DragStartingEventArgs e)
        {
            Console.WriteLine("Drag started!");
            if (sender is Border border && border.BindingContext is HMIVariableViewModel variable)
            {
                e.Data.Properties.Add("Variable", variable);
                e.Data.Text = variable.Name;
            }
        }

        private void OnCanvasDrop(object sender, DropEventArgs e)
        {
            Console.WriteLine("Drop event received!");

            if (e.Data.Properties.TryGetValue("Variable", out var variableObj) &&
                variableObj is HMIVariableViewModel variable)
            {
                // Ziskaj poziciu drop-u
                var dropPosition = e.GetPosition(SchemaCanvas);
                if (dropPosition.HasValue)
                {
                    PlaceVariableOnCanvas(variable, dropPosition.Value.X, dropPosition.Value.Y);
                }
            }
        }

        private void PlaceVariableOnCanvas(HMIVariableViewModel variable, double x, double y)
        {
            // Vytvor vizualny element pre premennu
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

            // Pridaj gesture recognizers pre pohyb a sklovanie
            var panGesture = new PanGestureRecognizer();
            panGesture.PanUpdated += (s, e) => OnVariablePan(s, e, variableView);
            variableView.GestureRecognizers.Add(panGesture);

            var pinchGesture = new PinchGestureRecognizer();
            pinchGesture.PinchUpdated += (s, e) => OnVariablePinch(s, e, variableView);
            variableView.GestureRecognizers.Add(pinchGesture);

            // Nastav poziciu a pridaj do canvas
            AbsoluteLayout.SetLayoutBounds(variableView, new Rect(x, y, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
            SchemaCanvas.Children.Add(variableView);

            // Ulozenie do kolekcie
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

                // Obmedzenie na canvas
                newX = Math.Max(0, Math.Min(newX, SchemaCanvas.Width - variableView.Width));
                newY = Math.Max(0, Math.Min(newY, SchemaCanvas.Height - variableView.Height));

                AbsoluteLayout.SetLayoutBounds(variableView, new Rect(newX, newY, bounds.Width, bounds.Height));

                // Aktualizuj v kolekcii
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
                var scale = Math.Max(0.5, Math.Min(3.0, e.Scale)); // Obmedzenie skaly
                variableView.Scale = scale;

                // Aktualizuj v kolekcii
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
                    PickerTitle = "Vyberte obrazok schemy",
                    FileTypes = FilePickerFileType.Images
                });

                if (result != null)
                {
                    // Skopiruj subor do local storage
                    var localFilePath = System.IO.Path.Combine(FileSystem.AppDataDirectory, "schema_" + result.FileName);

                    using var sourceStream = await result.OpenReadAsync();
                    using var localStream = File.Create(localFilePath);
                    await sourceStream.CopyToAsync(localStream);

                    SchemaImageSource = localFilePath;
                    await DisplayAlert("Uspesne", "Schema bola nahrata.", "OK");
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Chyba", $"Nepodarilo sa nahrat schemu: {ex.Message}", "OK");
            }
        }

        private async void OnSaveLayoutClicked(object sender, EventArgs e)
        {
            try
            {
                var layout = new HMILayout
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
                var filePath = System.IO.Path.Combine(FileSystem.AppDataDirectory, $"hmi_layout_{ProfileName}.json");
                // Zapis s UTF-8 encodingom
                await File.WriteAllTextAsync(filePath, json, Encoding.UTF8);

                await DisplayAlert("Uspesne", "Layout bol ulozeny.", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Chyba", $"Nepodarilo sa ulozit layout: {ex.Message}", "OK");
            }
        }

        private async void OnLoadLayoutClicked(object sender, EventArgs e)
        {
            try
            {
                var filePath = System.IO.Path.Combine(FileSystem.AppDataDirectory, $"hmi_layout_{ProfileName}.json");
                if (!File.Exists(filePath))
                {
                    await DisplayAlert("Info", "Ziadny ulozeny layout neexistuje.", "OK");
                    return;
                }

                var json = await File.ReadAllTextAsync(filePath, Encoding.UTF8);
                var layout = JsonSerializer.Deserialize<HMILayout>(json);

                if (layout != null)
                {
                    // Nacitaj schemu
                    SchemaImageSource = layout.SchemaImagePath;

                    // Vymaz existujuce premenne
                    foreach (var pv in PlacedVariables)
                    {
                        SchemaCanvas.Children.Remove(pv.View);
                    }
                    PlacedVariables.Clear();

                    // Obnov ulozene premenne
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

                    await DisplayAlert("Uspesne", "Layout bol nacitany.", "OK");
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Chyba", $"Nepodarilo sa nacitat layout: {ex.Message}", "OK");
            }
        }

        private async void OnBackClicked(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(profileName))
            {
                await Shell.Current.GoToAsync($"//MainPage?profile={Uri.EscapeDataString(profileName)}");
            }
            else
            {
                await Shell.Current.GoToAsync("//MainPage");
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // Helper triedy
    public class HMIVariableViewModel : INotifyPropertyChanged
    {
        public PLCVariable Variable { get; set; } = new();
        public PLCConfig PLCConfig { get; set; } = new();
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

    public class HMILayout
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
