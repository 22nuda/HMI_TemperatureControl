using Microsoft.Maui.Controls;
using System.Threading.Tasks;

namespace HMI_TemperatureControl
{
    public static class NotificationService
    {
        public static async Task ShowPLCDisconnectedAsync(string plcName)
        {
            var shell = Shell.Current;
            if (shell?.CurrentPage != null)
            {
                await shell.CurrentPage.DisplayAlert(
                    "PLC Disconnected", 
                    $"Connection to {plcName} has been lost. Attempting to reconnect...", 
                    "OK");
            }
        }

        public static async Task ShowPLCReconnectedAsync(string plcName)
        {
            var shell = Shell.Current;
            if (shell?.CurrentPage != null)
            {
                await shell.CurrentPage.DisplayAlert(
                    "PLC Reconnected", 
                    $"Connection to {plcName} has been restored.", 
                    "OK");
            }
        }

        public static async Task ShowToastAsync(string message)
        {
#if ANDROID || IOS
            // TODO: Implement platform-specific toast notification here.
            // For now, fallback to DisplayAlert as a placeholder.
            var shell = Shell.Current;
            if (shell?.CurrentPage != null)
            {
                await shell.CurrentPage.DisplayAlert("Notification", message, "OK");
            }
#else
            // For Windows, use DisplayAlert as fallback
            var shell = Shell.Current;
            if (shell?.CurrentPage != null)
            {
                await shell.CurrentPage.DisplayAlert("Notification", message, "OK");
            }
#endif
        }
    }
}