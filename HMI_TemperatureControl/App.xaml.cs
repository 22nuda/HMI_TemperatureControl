using Microsoft.Maui.Controls;
using System.Linq;

namespace HMI_TemperatureControl
{
    public partial class App : Application
    {
        private BackgroundDataService? _backgroundDataService;

        public App()
        {
            InitializeComponent();

            // Načítanie profilov
            ProfileManager.LoadProfiles();

            // Použitie všetkých PLC konfigurácií zo všetkých profilov
            var allPlcConfigs = ProfileManager.Profiles.SelectMany(p => p.PLCs).ToList();

            // Spustenie background služby
            _backgroundDataService = new BackgroundDataService(allPlcConfigs);
            _backgroundDataService.Start();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell());
        }

        protected override void OnStopped()
        {
            _backgroundDataService?.Dispose();
            base.OnStopped();
        }
    }
}
