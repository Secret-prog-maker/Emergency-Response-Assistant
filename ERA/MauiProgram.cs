using Microsoft.Extensions.Logging;
using Plugin.LocalNotification.AndroidOption;
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models.AndroidOption;


namespace ERA;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        builder
            .UseMauiApp<App>()
            .UseLocalNotification(config =>
            {
                config.AddAndroid(android =>
                {
                    android.AddChannel(new AndroidNotificationChannelRequest
                    {
                        Id = "alert_high",
                        Name = "High priority",
                        Description = "Urgent reports",
                        Importance = AndroidImportance.Max,
                        Sound = "alert_high"
                    });
                    android.AddChannel(new AndroidNotificationChannelRequest
                    {
                        Id = "alert_medium",
                        Name = "Medium priority",
                        Description = "Medium reports",
                        Importance = AndroidImportance.High,
                        Sound = "alert_medium"
                    });
                    android.AddChannel(new AndroidNotificationChannelRequest
                    {
                        Id = "alert_low",
                        Name = "Low priority",
                        Description = "Low reports",
                        Importance = AndroidImportance.High,
                        Sound = "alert_low"
                    });
                });
            })
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });
            


        builder.Services.AddSingleton<FirebaseService>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<ReportIncidentPage>();


#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}