using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using SofaCoop.Core;

namespace SofaCoop.App.Screens;

public abstract class Screen(Shell shell) : INotifyPropertyChanged
{
    private readonly CancellationTokenSource _leaving = new();
    private CancellationTokenSource? _backdrop;
    private readonly Queue<GameArt> _recent = [];

    public event PropertyChangedEventHandler? PropertyChanged;

    public abstract string Title { get; }

    protected Shell Shell { get; } = shell;

    /// <summary>Falso onde B não faz nada, para a dica do rodapé sumir.</summary>
    public virtual bool CanGoBack => true;

    /// <summary>A tela inicial mostra a marca no lugar do título.</summary>
    public virtual bool IsHome => false;

    /// <summary>LB e RB trocam de lista.</summary>
    public virtual bool HasTabs => false;

    /// <summary>O jogo cuja arte ocupa o fundo.</summary>
    public GameArt? Backdrop { get; private set; }

    /// <summary>Cancelado quando a pessoa sai: imagem que ninguém vai ver não é baixada.</summary>
    protected CancellationToken Leaving => _leaving.Token;

    public virtual void OnFocus(object? item) { }

    public virtual void SwitchTab(int step) { }

    public void Close()
    {
        _leaving.Cancel();
        _backdrop?.Cancel();
    }

    public virtual void Back() => Shell.Home();

    public virtual void OnPads(IReadOnlyList<PadState> pads) { }

    protected void SetBackdrop(GameArt art)
    {
        _backdrop?.Cancel();
        _backdrop = new CancellationTokenSource();
        Backdrop = art;
        Changed(nameof(Backdrop));
        art.ShowHero(_backdrop.Token);
        // Os últimos ficam, para a troca de fundo e para quem volta um jogo.
        _recent.Enqueue(art);
        while (_recent.Count > 4)
        {
            var old = _recent.Dequeue();
            if (!_recent.Contains(old)) old.DropHero();
        }
    }

    protected void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>Ação de botão. Erro vira tela de erro com a opção de repetir.</summary>
public sealed class ActionCommand(Shell shell, Func<Task> action) : ICommand
{
    private bool _running;

    public ActionCommand(Shell shell, Action action) : this(shell, () =>
    {
        action();
        return Task.CompletedTask;
    })
    {
    }

    public event EventHandler? CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public async void Execute(object? parameter)
    {
        // Apertar A duas vezes rápido não pode iniciar duas instalações.
        if (_running) return;
        _running = true;
        var from = shell.Current;
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
            shell.Home();
        }
        catch (Exception ex)
        {
            shell.ShowError(ex, from, () => Execute(parameter));
        }
        finally
        {
            _running = false;
        }
    }
}
