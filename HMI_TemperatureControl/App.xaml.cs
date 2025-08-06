using Microsoft.Extensions.DependencyInjection;

namespace HMI_TemperatureControl
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            MainPage = new NavigationPage(new MainPage());
            
            // Manually start the BackgroundDataService
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(1000); // Give DI container time to initialize
                    var backgroundService = Handler?.MauiContext?.Services?.GetService<BackgroundDataService>();
                    if (backgroundService != null)
                    {
                        await backgroundService.StartAsync(CancellationToken.None);
                        System.Diagnostics.Debug.WriteLine("[App] BackgroundDataService started manually");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("[App] BackgroundDataService not found in DI container");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[App] Failed to start BackgroundDataService: {ex.Message}");
                }
            });
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell());
        }
    }
}