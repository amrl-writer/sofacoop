using Avalonia;
using SofaCoop.App.Services;

namespace SofaCoop.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SofaCoop");
        var service = new CoopService(new CoopServiceOptions(data));
        AppDomain.CurrentDomain.UnhandledException += (_, e) => service.Log.Write($"falha fatal: {e.ExceptionObject}");
        service.Log.Write($"SofaCoop {CoopService.Version} aberto");
        return AppBuilder.Configure(() => new App(service)).UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args);
    }
}
