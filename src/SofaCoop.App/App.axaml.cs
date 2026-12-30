using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SofaCoop.App.Screens;
using SofaCoop.App.Services;
using SofaCoop.App.Views;
using SofaCoop.Platform.Input;

namespace SofaCoop.App;

public sealed class App(CoopService? service) : Application
{
    /// <summary>Exigido pelo compilador de XAML e usado nos testes de tela.</summary>
    public App() : this(null)
    {
    }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (service is not null && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var shell = new Shell(service);
            desktop.MainWindow = new ShellWindow(shell, new PadReader(service.OwnPads));
            shell.Start();
            _ = Task.Run(service.Covers.Trim);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
