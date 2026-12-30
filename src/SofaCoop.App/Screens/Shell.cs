using System.ComponentModel;
using SofaCoop.App.Services;
using SofaCoop.Core;
using SofaCoop.Core.Launch;

namespace SofaCoop.App.Screens;

/// <summary>Guarda a tela atual e o que todas as telas usam.</summary>
public sealed class Shell : INotifyPropertyChanged
{
    private SearchScreen? _search;

    public Shell(CoopService service)
    {
        Service = service;
        Current = new LibraryScreen(this, recovered: false);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action? QuitRequested;

    public event Action? FullScreenChanged;

    /// <summary>Uma lista mudou por inteiro: o foco vai para o primeiro botão desta classe.</summary>
    public event Action<string>? FocusRequested;

    public CoopService Service { get; }

    /// <summary>A lista aberta na tela inicial.</summary>
    public int LastTab { get; set; }

    /// <summary>O jogo aberto por último na tela inicial.</summary>
    public string? LastCard { get; set; }

    public Screen Current { get; private set; }

    public IReadOnlyList<PadState> Pads { get; private set; } = [];

    /// <summary>Lê os controles agora, de qualquer thread. Preenchido pela janela.</summary>
    public Func<IReadOnlyList<PadState>> ReadPads { get; set; } = () => [];

    /// <summary>Preenchido pela janela.</summary>
    public Func<string, Task> CopyText { get; set; } = _ => Task.CompletedTask;

    /// <summary>Preenchido pela janela.</summary>
    public Func<Task<string?>> ReadClipboard { get; set; } = () => Task.FromResult<string?>(null);

    /// <summary>Tela em que o launcher está, em pixels. Preenchido pela janela.</summary>
    public Func<ScreenArea> FindScreen { get; set; } = () => new ScreenArea(0, 0, 1920, 1080);

    /// <summary>Preenchido pela janela.</summary>
    public Func<Uri, Task> OpenPage { get; set; } = _ => Task.CompletedTask;

    /// <summary>Preenchido pela janela.</summary>
    public Action Minimize { get; set; } = () => { };

    /// <summary>Traz de volta depois de <see cref="Minimize"/>. Preenchido pela janela.</summary>
    public Action Restore { get; set; } = () => { };

    /// <summary>A última partida pedida. Quem acompanha uma anterior não mexe mais na tela.</summary>
    public object? Playing { get; private set; }

    public object StartPlaying() => Playing = new object();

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

    public void RequestFocus(string kind) => FocusRequested?.Invoke(kind);

    public void Go(Screen screen)
    {
        // A busca continua viva por trás do jogo aberto nela.
        // E a tela de erro volta para a tela de onde veio.
        if (Current != screen && Current != _search && screen is not ErrorScreen) Current.Close();
        Current = screen;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Current)));
    }

    /// <summary>Volta para onde a pessoa estava escolhendo: a busca, se veio dela, ou a biblioteca.</summary>
    public void Home()
    {
        _search?.Refresh();
        Go(_search is null ? new LibraryScreen(this, recovered: false) : _search);
    }

    public void OpenSearch() => Go(_search = new SearchScreen(this));

    public void LeaveSearch()
    {
        _search?.Close();
        _search = null;
        Home();
    }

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
