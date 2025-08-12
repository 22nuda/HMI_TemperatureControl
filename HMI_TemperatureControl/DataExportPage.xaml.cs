using CsvHelper;
using CsvHelper.Configuration;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;

namespace HMI_TemperatureControl
{
    public partial class DataExportPage : ContentPage
    {
        private readonly DatabaseService _databaseService;
        public ObservableCollection<PLCDataRecord> Records { get; set; } = new();

        public DataExportPage()
        {
            InitializeComponent();
            _databaseService = new DatabaseService();
            BindingContext = this;
            LoadRecords();
        }

        private async void LoadRecords()
        {
            var data = await _databaseService.GetAllRecordsAsync();
            Records.Clear();
            data.ForEach(r => Records.Add(r));
        }

        private async void OnExportClicked(object sender, EventArgs e)
        {
            var records = await _databaseService.GetAllRecordsAsync();
            var fileName = $"PLCData_{DateTime.Now:yyyyMMddHHmmss}.csv";
            var filePath = Path.Combine(FileSystem.AppDataDirectory, fileName);

            using var writer = new StreamWriter(filePath);
            using var csv = new CsvWriter(writer, new CsvConfiguration(CultureInfo.InvariantCulture));

            await csv.WriteRecordsAsync(records);
            await DisplayAlert("Export úspešný", $"Súbor uložený ako {fileName}", "OK");
        }
    }
}
