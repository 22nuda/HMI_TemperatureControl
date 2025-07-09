using Microsoft.Maui.Controls;

namespace HMI_TemperatureControl
{
    public partial class MainPage : ContentPage
    {
        private readonly TemperatureViewModel _viewModel;

        public MainPage(TemperatureViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            BindingContext = _viewModel;

            // Reakcia na úspešný zápis referencie
            _viewModel.ReferenceWritten += async (s, e) =>
            {
                await DisplayAlert(
                    "Referenčná teplota",
                    $"Referenčná hodnota {e.Value:0.0} °C bola úspešne zapísaná.",
                    "OK"
                );
            };
        }

        // Zmena počtu zobrazovaných bodov v grafe (z Pickeru)
        private void OnItemCountChanged(object sender, EventArgs e)
        {
            if (BindingContext is TemperatureViewModel vm &&
                sender is Picker picker &&
                picker.SelectedItem is int count)
            {
                vm.DisplayedItemCount = count;
            }
        }
    }
}
