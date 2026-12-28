using System.ComponentModel;
using SofaCoop.App.Services;
using SofaCoop.Core;

namespace SofaCoop.App.Screens;

/// <summary>Guarda a tela atual e o que todas as telas usam.</summary>
public sealed class Shell : INotifyPropertyChanged
{
    public Shell(CoopService service)
    {
        Service = service;
        Current = new LibraryScreen(this, recovered: false);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action? QuitRequested;

    public event Action? FullScreenChanged;

    public CoopService Service { get; }

    public Screen Current { get; private set; }

    public IReadOnlyList<PadState> Pads { get; private set; } = [];

    /// <summary>Preenchido pela janela.</summary>
    public Func<string, Task> CopyText { get; set; } = _ => Task.CompletedTask;

    /// <summary>Preenchido pela janela.</summary>
    public Func<Uri, Task> OpenPage { get; set; } = _ => Task.CompletedTask;

    /// <summary>Chamar depois de a janela existir, para uma falha aparecer na tela em vez de impedir a abertura.</summary>
    public void Start()
    {
        try
        {
            if (Service.RecoverAll()) Go(new LibraryScreen(this, recovered: true));
        }
        catch (Exception ex)
        {
            ShowError(ex, Current, Start);
        }
    }

    public void Go(Screen screen)
    {
        Current = screen;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Current)));
    }

    public void Home() => Go(new LibraryScreen(this, recovered: false));

    public void ShowError(Exception error, Screen from, Action retry)
    {
        Service.Log.Write(error.ToString());
        Go(new ErrorScreen(this, error, from, retry));
    }

    public void SetPads(IReadOnlyList<PadState> pads)
    {
        Pads = pads;
        Current.OnPads(pads);
    }

    public void SetFullScreen(bool value)
    {
        Service.Settings.FullScreen = value;
        Service.SaveSettings();
        FullScreenChanged?.Invoke();
    }

    public void Quit() => QuitRequested?.Invoke();
}
