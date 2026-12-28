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

namespace SofaCoop.App.Views;

/// <summary>Única janela. Liga controle e teclado ao foco e às telas.</summary>
public sealed partial class ShellWindow : Window
{
    private readonly Shell _shell;
    private readonly IPadReader _pads;
    private readonly PadNavigator _navigator = new();
    private readonly DispatcherTimer _timer;

    /// <summary>Exigido pelo compilador de XAML.</summary>
    public ShellWindow() => throw new NotSupportedException();

    public ShellWindow(Shell shell, IPadReader pads)
    {
        _shell = shell;
        _pads = pads;
        DataContext = shell;
        InitializeComponent();

        shell.CopyText = text => Clipboard?.SetTextAsync(text) ?? Task.CompletedTask;
        shell.OpenPage = page => Launcher.LaunchUriAsync(page);
        shell.QuitRequested += Close;
        shell.FullScreenChanged += ApplyFullScreen;
        shell.PropertyChanged += (_, _) => Dispatcher.UIThread.Post(FocusDefault, DispatcherPriority.Loaded);
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        Opened += (_, _) => FocusDefault();
        ApplyFullScreen();

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Input, (_, _) => Poll(Stopwatch.GetElapsedTime(0)));
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
    }

    internal void Poll(TimeSpan now)
    {
        var pads = _pads.Read();
        _shell.SetPads(pads);
        if (_navigator.Update(pads, now, IsActive) is { } action) Do(action);
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        NavAction? action = e.Key switch
        {
            Key.Up => NavAction.Up,
            Key.Down => NavAction.Down,
            Key.Left => NavAction.Left,
            Key.Right => NavAction.Right,
            Key.Enter or Key.Space => NavAction.Confirm,
            Key.Escape or Key.Back => NavAction.Back,
            _ => null,
        };
        if (e.Key == Key.F11) _shell.SetFullScreen(!_shell.Service.Settings.FullScreen);
        if (action is null) return;
        e.Handled = true;
        Do(action.Value);
    }

    private void Do(NavAction action)
    {
        if (action == NavAction.Back) _shell.Current.Back();
        else if (Focused() is not { } focused) FocusDefault();
        else if (action == NavAction.Confirm) focused.Command?.Execute(focused.CommandParameter);
        else if (Nearest(focused, action) is { } next) Focus(next);
    }

    private Button? Focused() => Buttons().FirstOrDefault(b => b.IsFocused);

    private IEnumerable<Button> Buttons() => Stage.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled);

    private void FocusDefault()
    {
        Stage.UpdateLayout();
        var buttons = Buttons().ToList();
        if ((buttons.FirstOrDefault(b => b.Classes.Contains("primary") || b.Classes.Contains("card")) ?? buttons.FirstOrDefault()) is { } button) Focus(button);
    }

    private static void Focus(Button button)
    {
        button.Focus(NavigationMethod.Directional);
        button.BringIntoView();
    }

    /// <summary>O botão mais próximo na direção pedida; desalinhamento pesa mais que distância.</summary>
    private Button? Nearest(Button from, NavAction direction)
    {
        var origin = Center(from);
        return Buttons()
            .Where(b => b != from)
            .Select(b =>
            {
                var delta = Center(b) - origin;
                var (along, across) = direction switch
                {
                    NavAction.Up => (-delta.Y, delta.X),
                    NavAction.Down => (delta.Y, delta.X),
                    NavAction.Left => (-delta.X, delta.Y),
                    _ => (delta.X, delta.Y),
                };
                return (Button: b, Along: along, Score: along + (2 * Math.Abs(across)));
            })
            .Where(c => c.Along > 1)
            .OrderBy(c => c.Score)
            .FirstOrDefault().Button;
    }

    private Point Center(Button button) => button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), Stage) ?? default;

    private void ApplyFullScreen() => WindowState = _shell.Service.Settings.FullScreen ? WindowState.FullScreen : WindowState.Normal;
}
