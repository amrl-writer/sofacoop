using System.Globalization;
using System.Text.RegularExpressions;

namespace SofaCoop.Core.Launch;

/// <param name="Player">De 1 em diante.</param>
/// <param name="Device">"gamepad0" a "gamepad3", ou "kbm" para teclado e mouse.</param>
/// <param name="Room">Nome da sala que junta as cópias.</param>
public sealed record InstanceContext(int Player, int Players, string Device, ScreenArea Area, string Room, string? PhotonAppId);

/// <param name="Device">Como o mod chama o aparelho.</param>
/// <param name="Slot">Qual controle é na tela do launcher, de 0 a 3. Nulo para teclado e mouse e para controle que o launcher não vê.</param>
public sealed record PlayerDevice(string Device, int? Slot)
{
    public const string Keyboard = "kbm";
}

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
    /// Um aparelho por jogador, na ordem dos controles ligados. Faltando gente, completa com teclado e mouse.
    /// Os de Xbox usam o número do Windows. Os de PlayStation são contados pelo jogo a partir de zero, numa lista
    /// que inclui os de Xbox em ordem desconhecida: por isso os dois tipos não entram juntos.
    /// </summary>
    public static IReadOnlyList<PlayerDevice> AssignDevices(IReadOnlyList<PadState> pads, int players)
    {
        var xbox = pads.Where(p => !p.PlayStation).ToList();
        var devices = (xbox.Count > 0
            ? xbox.Select(p => new PlayerDevice(Pad(p.Slot), p.Slot))
            : pads.Select((p, i) => new PlayerDevice(Pad(i), p.Slot))).Take(players).ToList();
        if (devices.Count < players) devices.Add(new PlayerDevice(PlayerDevice.Keyboard, null));
        // Controle que o launcher não vê pode ser visto pelo jogo. Um número abaixo do total cairia num que já é de alguém.
        for (var number = pads.Count; devices.Count < players; number++)
            if (devices.All(d => d.Device != Pad(number))) devices.Add(new PlayerDevice(Pad(number), null));
        return devices;
    }

    private static string Pad(int number) => string.Create(CultureInfo.InvariantCulture, $"gamepad{number}");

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
