using System.Globalization;
using System.Text.RegularExpressions;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Launch;

/// <param name="Player">De 1 em diante.</param>
/// <param name="Device">"gamepad0" a "gamepad3", ou "kbm" para teclado e mouse.</param>
/// <param name="Room">Nome da sala que junta as cópias.</param>
public sealed record InstanceContext(int Player, int Players, string Device, ScreenArea Area, string Room, string? PhotonAppId);

/// <summary>
/// Preenche os argumentos de uma receita. Só aceita nomes de argumento e campos de listas fechadas:
/// não há expressão, variável de ambiente nem comando (ADR 0002 e 0010).
/// </summary>
public static partial class InstanceArguments
{
    private static readonly HashSet<string> Fields = new(StringComparer.Ordinal)
    {
        "player", "players", "device", "x", "y", "width", "height", "room", "photonAppId",
    };

    public static bool IsValid(string argument) =>
        argument.Length is > 0 and <= 200
        && !argument.Any(char.IsControl)
        && FieldPattern().Matches(argument).All(m => Fields.Contains(m.Groups[1].Value))
        && ShapePattern().IsMatch(argument)
        && FieldPattern().Replace(argument, "").IndexOfAny(['{', '}', '"']) < 0;

    public static IReadOnlyList<string> Expand(IReadOnlyList<string> arguments, InstanceContext context) =>
        arguments.Select(argument => FieldPattern().Replace(argument, match => Value(match.Groups[1].Value, context))).ToList();

    /// <summary>
    /// Um aparelho por jogador: os controles ligados, na ordem. Faltando gente, completa com teclado e mouse.
    /// </summary>
    public static IReadOnlyList<string> AssignDevices(IReadOnlyList<int> padSlots, PlayerRange players)
    {
        var devices = padSlots.Take(players.Max).Select(slot => string.Create(CultureInfo.InvariantCulture, $"gamepad{slot}")).ToList();
        if (devices.Count < players.Min) devices.Add("kbm");
        // Controle que o XInput não vê pode ser visto pelo jogo.
        for (var slot = 0; devices.Count < players.Min; slot++)
            if (!padSlots.Contains(slot)) devices.Add(string.Create(CultureInfo.InvariantCulture, $"gamepad{slot}"));
        return devices;
    }

    private static string Value(string field, InstanceContext c) => field switch
    {
        "player" => Number(c.Player),
        "players" => Number(c.Players),
        "device" => c.Device,
        "x" => Number(c.Area.X),
        "y" => Number(c.Area.Y),
        "width" => Number(c.Area.Width),
        "height" => Number(c.Area.Height),
        "room" => c.Room,
        "photonAppId" => c.PhotonAppId ?? throw new InvalidOperationException("falta o código da Photon"),
        _ => throw new InvalidOperationException($"campo desconhecido: {field}"),
    };

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Opções de janela da Unity, opções do mod e valores simples. Fica de fora tudo que faria outro
    /// programa executar código ou gravar arquivo, como -c e -logFile. Mod novo exige mudar aqui.
    /// </summary>
    [GeneratedRegex("^(-popupwindow|-screen-(fullscreen|width|height)|--split-[a-z]+(=[^\\\\/:]*)?|[0-9]{1,5}|\\{[A-Za-z]+\\})\\z")]
    private static partial Regex ShapePattern();

    [GeneratedRegex("\\{([A-Za-z]+)\\}")] private static partial Regex FieldPattern();
}
