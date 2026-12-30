using System.ComponentModel;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Games;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Screens;

/// <summary>Pôster e fundo de um jogo. Começa com um pôster desenhado aqui e troca pela capa quando ela chega.</summary>
public sealed class GameArt : INotifyPropertyChanged
{
    private static readonly (string Top, string Bottom)[] Palettes =
        [("#E0793B", "#4A1530"), ("#2C9C8C", "#0F2A4A"), ("#7A5BE0", "#251345"), ("#D9506A", "#3A1144"), ("#3C7DD9", "#141F52"), ("#C99A2E", "#4A2213")];

    private readonly CoverStore _covers;
    private readonly GameEntry? _entry;
    private readonly uint _appId;
    private readonly CancellationToken _cancellation;

    public GameArt(CoverStore covers, string name, uint appId, GameEntry? entry, RecipeCategory? category = null, CancellationToken cancellation = default)
    {
        (_covers, _appId, _entry, _cancellation) = (covers, appId, entry, cancellation);
        // "Cemu (Wii U)" vira título e linha de apoio.
        var open = name.IndexOf(" (", StringComparison.Ordinal);
        (Name, Detail) = open > 0 && name.EndsWith(')') ? (name[..open], name[(open + 2)..^1]) : (name, null);
        Label = category is { } kind ? Texts.Category(kind) : null;
        var (top, bottom) = Palettes[name.Aggregate(0u, (hash, c) => unchecked((hash * 121) + c)) % Palettes.Length];
        Paint = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.1, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.9, 1, RelativeUnit.Relative),
            GradientStops = [new GradientStop(Color.Parse(top), 0), new GradientStop(Color.Parse(bottom), 1)],
        };
        Cover = covers.Peek(appId, ArtKind.Cover);
        if (Cover is null) _ = LoadCoverAsync();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; }

    public string? Detail { get; }

    public string? Label { get; }

    public IBrush Paint { get; }

    public Bitmap? Cover { get; private set; }

    /// <summary>Imagem larga. Só é buscada depois de <see cref="ShowHero"/>.</summary>
    public Bitmap? Hero { get; private set; }

    /// <summary>Chamar quando este jogo for o fundo da tela.</summary>
    public void ShowHero(CancellationToken cancellation)
    {
        if (Hero is null) _ = LoadHeroAsync(cancellation);
    }

    /// <summary>A imagem larga ocupa 5 MB na memória. Sai quando o jogo já ficou para trás.</summary>
    public void DropHero() => Hero = null;

    private async Task LoadCoverAsync()
    {
        if (await _covers.LoadAsync(_appId, _entry, ArtKind.Cover, _cancellation) is not { } image) return;
        Cover = image;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Cover)));
    }

    private async Task LoadHeroAsync(CancellationToken cancellation)
    {
        if (await _covers.LoadAsync(_appId, _entry, ArtKind.Hero, cancellation) is not { } image) return;
        Hero = image;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Hero)));
    }
}
