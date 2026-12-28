using Avalonia.Data.Converters;
using Avalonia.Media;

namespace SofaCoop.App.Screens;

public static class PlayerColors
{
    private static readonly IBrush[] Brushes =
        [Brush.Parse("#FFB454"), Brush.Parse("#4FC9B0"), Brush.Parse("#FF7D6B"), Brush.Parse("#A78BFA")];

    public static IValueConverter Converter { get; } = new FuncValueConverter<int, IBrush>(i => Brushes[i % Brushes.Length]);
}
