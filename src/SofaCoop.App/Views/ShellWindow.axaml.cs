using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SofaCoop.App.Screens;
using SofaCoop.Core;
using SofaCoop.Core.Launch;
using SofaCoop.Platform.Steam;

namespace SofaCoop.App.Views;

/// <summary>Única janela. Liga controle e teclado ao foco e às telas.</summary>
public sealed partial class ShellWindow : Window
{
    private readonly Shell _shell;
    private readonly IPadReader _pads;
    private readonly PadNavigator _navigator = new();
    private static readonly TimeSpan JoyConPace = TimeSpan.FromMilliseconds(250);
    private readonly DispatcherTimer _timer;
    private TimeSpan _joyConsAt;

    /// <summary>Verdadeiro enquanto a pessoa digita: aí Enter abre o primeiro resultado.</summary>
    private bool _typing;
    private bool _eraseHeld;

    /// <summary>Onde fica o jogo escolhido, a partir da borda da tela.</summary>
    private const double ShelfStart = 96;

    /// <summary>Exigido pelo compilador de XAML.</summary>
    public ShellWindow() => throw new NotSupportedException();

    public ShellWindow(Shell shell, IPadReader pads)
    {
        _shell = shell;
        _pads = pads;
        DataContext = shell;
        InitializeComponent();

        shell.ReadPads = pads.Read;
        shell.CopyText = text => Clipboard?.SetTextAsync(text) ?? Task.CompletedTask;
        shell.ReadClipboard = async () => Clipboard is null ? null : await Clipboard.TryGetTextAsync();
        // Sem a barra de tarefas: ela ficaria por cima da cópia de baixo.
        shell.FindScreen = () => (Screens.ScreenFromWindow(this) ?? Screens.Primary)?.WorkingArea is { } b ? new ScreenArea(b.X, b.Y, b.Width, b.Height) : new ScreenArea(0, 0, 1920, 1080);
        shell.OpenPage = page => Launcher.LaunchUriAsync(page);
        shell.Minimize = () => WindowState = WindowState.Minimized;
        shell.Restore = () =>
        {
            if (WindowState != WindowState.Minimized) return;
            ApplyFullScreen();
            Activate();
        };
        shell.QuitRequested += Close;
        shell.FullScreenChanged += ApplyFullScreen;
        shell.PropertyChanged += (_, _) => Dispatcher.UIThread.Post(FocusDefault, DispatcherPriority.Loaded);
        shell.FocusRequested += kind => Dispatcher.UIThread.Post(() => FocusFirst(kind), DispatcherPriority.Loaded);
        AddHandler(GotFocusEvent, (_, e) => _shell.Current.OnFocus((e.Source as Button)?.DataContext));
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => _eraseHeld &= e.Key != Key.Back, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnText, RoutingStrategies.Tunnel);
        Opened += (_, _) => FocusDefault();
        ApplyFullScreen();

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Input, (_, _) => Poll(Stopwatch.GetElapsedTime(0)));
        _timer.Start();
        Closing += (_, e) =>
        {
            if (!shell.Service.CopiesOpen || e.CloseReason == WindowCloseReason.OSShutdown) return;
            e.Cancel = true;
            shell.ShowError(new LaunchException(LaunchFailure.AlreadyOpen), shell.Current, Close);
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            (_pads as IDisposable)?.Dispose();
            (_shell.Service.JoyCons as IDisposable)?.Dispose();
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // Voltar da barra de tarefas pode trazer a janela em tamanho normal.
        if (change.Property == WindowStateProperty && change.GetOldValue<WindowState>() == WindowState.Minimized && _shell is not null && WindowState == WindowState.Normal) ApplyFullScreen();
    }

    /// <summary>Para o teste ser dono do relógio. Sem isto, os dois contam o tempo ao mesmo tempo.</summary>
    internal void StopTimer() => _timer.Stop();

    internal void Poll(TimeSpan now)
    {
        _shell.Service.JoyCons.InFront = WindowState != WindowState.Minimized;
        if (now >= _joyConsAt)
        {
            _joyConsAt = now + JoyConPace;
            _shell.Service.JoyCons.Tick();
        }

        var pads = _pads.Read();
        _shell.SetPads(pads);
        if (_navigator.Update(pads, now, IsActive) is { } action) Do(action);
    }

    private void OnText(object? sender, TextInputEventArgs e)
    {
        if (_shell.Current is not SearchScreen search || string.IsNullOrWhiteSpace(e.Text) || e.Text.Any(char.IsControl)) return;
        e.Handled = true;
        _typing = true;
        search.Type(e.Text);
    }

    /// <summary>Na busca, espaço e apagar escrevem em vez de confirmar e voltar.</summary>
    private bool TypeInSearch(Key key)
    {
        if (_shell.Current is not SearchScreen search) return false;
        if (key == Key.Space) search.Type(" ");
        else if (key == Key.Back)
        {
            // Segurar a tecla apaga tudo e para. Voltar exige um aperto novo.
            var held = _eraseHeld;
            _eraseHeld = true;
            _typing = search.Erase();
            return _typing || held;
        }
        else if (key != Key.Enter || !_typing) return false;
        else if (search.Results.Count == 0) return true;
        else search.Results[0].Open.Execute(null);
        _typing = key != Key.Enter;
        return true;
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (TypeInSearch(e.Key))
        {
            e.Handled = true;
            return;
        }

        NavAction? action = e.Key switch
        {
            Key.Up => NavAction.Up,
            Key.Down => NavAction.Down,
            Key.Left => NavAction.Left,
            Key.Right => NavAction.Right,
            Key.Enter or Key.Space => NavAction.Confirm,
            Key.Escape or Key.Back => NavAction.Back,
            Key.PageUp => NavAction.PreviousTab,
            Key.PageDown => NavAction.NextTab,
            _ => null,
        };
        if (e.Key == Key.F11) _shell.SetFullScreen(!_shell.Service.Settings.FullScreen);
        if (action is null) return;
        e.Handled = true;
        Do(action.Value);
    }

    private void Do(NavAction action)
    {
        _typing = false;
        if (action == NavAction.Back) _shell.Current.Back();
        else if (action is NavAction.PreviousTab or NavAction.NextTab) _shell.Current.SwitchTab(action == NavAction.NextTab ? 1 : -1);
        else if (Focused() is not { } focused) FocusDefault();
        else if (action == NavAction.Confirm) focused.Command?.Execute(focused.CommandParameter);
        else if (Nearest(focused, action) is { } next) Focus(next);
    }

    private Button? Focused() => Buttons().FirstOrDefault(b => b.IsFocused);

    /// <summary>As setas da barra de rolagem também são botões, mas não recebem foco: mirar nelas prenderia o controle.</summary>
    private IEnumerable<Button> Buttons() => Stage.GetVisualDescendants().OfType<Button>().Where(b => b.Focusable && b.IsEffectivelyVisible && b.IsEffectivelyEnabled);

    private void FocusFirst(string kind)
    {
        Stage.UpdateLayout();
        if (Buttons().FirstOrDefault(b => b.Classes.Contains(kind)) is { } button) Focus(button);
        else FocusDefault();
    }

    private void FocusDefault()
    {
        Stage.UpdateLayout();
        var buttons = Buttons().ToList();
        if ((buttons.LastOrDefault(b => b.Classes.Contains("start")) ?? buttons.FirstOrDefault(b => b.Classes.Contains("primary") || b.Classes.Contains("card")) ?? buttons.FirstOrDefault()) is { } button) Focus(button);
    }

    private static void Focus(Button button)
    {
        button.Focus(NavigationMethod.Directional);
        // Na tela inicial, a fileira anda e o jogo escolhido fica sempre no mesmo lugar, em cima do nome dele.
        if (button.Classes.Contains("shelf") && button.FindAncestorOfType<ScrollViewer>() is { } row && button.TranslatePoint(default, (Visual)row.Content!) is { } spot) row.Offset = new Vector(Math.Max(0, spot.X - ShelfStart), 0);
        else button.BringIntoView();
    }

    /// <summary>
    /// O botão mais próximo na direção pedida; desalinhamento pesa mais que distância.
    /// Mede entre bordas: pelo centro, uma linha larga pareceria longe mesmo estando ao lado.
    /// </summary>
    private Button? Nearest(Button from, NavAction direction)
    {
        var origin = Area(from);
        var options = Buttons()
            .Where(b => b != from)
            .Select(b =>
            {
                var area = Area(b);
                var delta = area.Center - origin.Center;
                var gapX = Math.Max(0, Math.Max(area.Left - origin.Right, origin.Left - area.Right));
                var gapY = Math.Max(0, Math.Max(area.Top - origin.Bottom, origin.Top - area.Bottom));
                var (ahead, along, across, drift) = direction switch
                {
                    NavAction.Up => (-delta.Y, gapY, gapX, delta.X),
                    NavAction.Down => (delta.Y, gapY, gapX, delta.X),
                    NavAction.Left => (-delta.X, gapX, gapY, delta.Y),
                    _ => (delta.X, gapX, gapY, delta.Y),
                };
                return (Button: b, Ahead: ahead, Along: along, Across: across, Score: along + (2 * across) + (0.1 * Math.Abs(drift)));
            })
            .Where(c => c.Ahead > 1)
            .OrderBy(c => c.Score)
            .ToList();
        if (direction is NavAction.Up or NavAction.Down) return options.FirstOrDefault().Button;
        // Direita e esquerda preferem a mesma linha; sem ninguém nela, só vale o que está inteiro para aquele lado.
        return (options.FirstOrDefault(c => c.Across == 0).Button) ?? options.FirstOrDefault(c => c.Along > 0).Button;
    }

    private Rect Area(Button button) => new(button.TranslatePoint(default, Stage) ?? default, button.Bounds.Size);

    private void ApplyFullScreen() => WindowState = _shell.Service.Settings.FullScreen ? WindowState.FullScreen : WindowState.Normal;
}
