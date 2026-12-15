using c5m._2d6Dungeon.Mobile.Files;
using c5m._2d6Dungeon.UI.Files;
using Microsoft.Extensions.Logging;

namespace c5m._2d6Dungeon.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();
        // The platform gives the directory; it is asked at every start because iOS moves it
        builder.Services.AddOfflineGame(FileSystem.AppDataDirectory, typeof(MauiProgram).Assembly);
        // Export and import of saves (Settings and both pickers); every target needs one
        builder.Services.AddSingleton<IFileExchange, DeviceFileExchange>();
        builder.Services.AddSingleton<MainPage>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
