using Microsoft.Maui.Storage;
using Microsoft.Maui.ApplicationModel;

namespace HMI_TemperatureControl
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            // Load profiles from storage
            ProfileManager.LoadProfiles();
            // Auto-navigate to MainPage with last used profile (if available)
            string lastProfileName = Preferences.Default.Get("LastProfileName", string.Empty);
            if (!string.IsNullOrEmpty(lastProfileName) &&
                ProfileManager.Profiles.Exists(p => p.Name == lastProfileName))
            {
                // Navigate after shell initialization
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    await GoToAsync($"//MainPage?profile={Uri.EscapeDataString(lastProfileName)}");
                });
            }
        }
    }
}
