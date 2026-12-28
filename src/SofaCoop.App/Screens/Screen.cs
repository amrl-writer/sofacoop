using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using SofaCoop.Core;

namespace SofaCoop.App.Screens;

public abstract class Screen(Shell shell) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public abstract string Title { get; }

    protected Shell Shell { get; } = shell;

    /// <summary>Falso onde B não faz nada, para a dica do rodapé sumir.</summary>
    public virtual bool CanGoBack => true;

    public virtual void Back() => Shell.Home();

    public virtual void OnPads(IReadOnlyList<PadState> pads) { }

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
