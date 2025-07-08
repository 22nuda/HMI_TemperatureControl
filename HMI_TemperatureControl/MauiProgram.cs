using Microsoft.Extensions.Logging;
using LiveChartsCore.SkiaSharpView.Maui; // Pridaj tento using
using SkiaSharp.Views.Maui.Controls.Hosting; // A aj tento

namespace HMI_TemperatureControl
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();

            builder
                .UseMauiApp<App>()
                .UseSkiaSharp()           // Nutné pre LiveCharts so SkiaSharp
                .UseLiveCharts()          // Aktivuje LiveCharts
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

#if DEBUG
            builder.Logging.AddDebug();
#endif
            builder.Services.AddSingleton<ModbusClient>();
            builder.Services.AddSingleton<TemperatureViewModel>();

            return builder.Build();
        }
    }
}
