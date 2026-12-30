using Avalonia;
using Avalonia.Threading;
using SofaCoop.App.Services;
using SofaCoop.Core.JoyCons;
using SofaCoop.Platform.JoyCons;

namespace SofaCoop.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SofaCoop");
        var pads = new VirtualPads();
        var service = new CoopService(new CoopServiceOptions(data)
        {
            // O aviso de Joy-Con novo vem de outra thread; as preferências são da tela.
            JoyCons = s => new JoyConHub([new JoyCon2Source(s.Log.Write), new JoyCon1Source(s.Log.Write)], pads, s.Settings.JoyCons, id => Dispatcher.UIThread.Post(() => s.RememberJoyCon(id)), s.Log.Write),
            OwnPads = () => pads.Plugged,
        });
        AppDomain.CurrentDomain.UnhandledException += (_, e) => service.Log.Write($"falha fatal: {e.ExceptionObject}");
        service.Log.Write($"SofaCoop {CoopService.Version} aberto");
        // A tela inicial precisa da lista: ela carrega enquanto o Windows prepara a janela.
        _ = Task.Run(() => service.Games);
        return AppBuilder.Configure(() => new App(service)).UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args);
    }
}
