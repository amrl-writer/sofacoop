using System.Globalization;
using System.Text.RegularExpressions;

namespace SofaCoop.Core.Launch;

/// <param name="Player">De 1 em diante.</param>
/// <param name="Device">"gamepad0", ou "kbm" para teclado e mouse.</param>
/// <param name="Room">Nome da sala que junta as cópias.</param>
public sealed record InstanceContext(int Player, int Players, string Device, ScreenArea Area, string Room, string? PhotonAppId);

/// <param name="Device">Como o mod chama o aparelho.</param>
/// <param name="Slot">Qual controle é na tela do launcher, de 0 a 3. Nulo para teclado e mouse.</param>
public sealed record PlayerDevice(string Device, int? Slot)
{
    public const string Keyboard = "kbm";

    /// <summary>Cada cópia enxerga um controle só, e ele é sempre o primeiro dela (ADR 0018).</summary>
    public const string Pad = "gamepad0";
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

    /// <summary>Número de conta de mentira, para as cópias se verem como pessoas diferentes. Só o emulador dentro das cópias usa; nunca chega à Steam.</summary>
    private const long FirstSteamId = 76561198100000000;

    private static readonly HashSet<string> TextFields = new(StringComparer.Ordinal) { "player", "players", "room", "steamId" };

    /// <summary>Texto que o launcher escreve num arquivo de configuração. Não vira comando: só os campos são trocados.</summary>
    public static bool IsValidText(string text) =>
        FieldPattern().Matches(text).All(m => TextFields.Contains(m.Groups[1].Value)) && FieldPattern().Replace(text, "").IndexOfAny(['{', '}']) < 0;

    public static string ExpandText(string text, InstanceContext context) => FieldPattern().Replace(text, match => Value(match.Groups[1].Value, context));

    public static bool IsValid(string argument) =>
        argument is { Length: > 0 and <= 200 }
        && !argument.Any(char.IsControl)
        && FieldPattern().Matches(argument).All(m => Fields.Contains(m.Groups[1].Value))
        && ShapePattern().IsMatch(argument)
        && FieldPattern().Replace(argument, "").IndexOfAny(['{', '}', '"']) < 0;

    public static IReadOnlyList<string> Expand(IReadOnlyList<string> arguments, InstanceContext context) =>
        arguments.Select(argument => FieldPattern().Replace(argument, match => Value(match.Groups[1].Value, context))).ToList();

    /// <summary>
    /// Um aparelho por jogador, na ordem dos controles ligados, de qualquer marca. Faltando um, completa com teclado
    /// e mouse. Faltando mais, reserva os números livres: o controle que for ligado depois já tem dono.
    /// </summary>
    public static IReadOnlyList<PlayerDevice> AssignDevices(IReadOnlyList<PadState> pads, int players)
    {
        var devices = pads.Take(players).Select(p => new PlayerDevice(PlayerDevice.Pad, p.Slot)).ToList();
        if (devices.Count < players) devices.Add(new PlayerDevice(PlayerDevice.Keyboard, null));
        devices.AddRange(Enumerable.Range(0, players).Where(slot => pads.All(p => p.Slot != slot)).Take(players - devices.Count).Select(slot => new PlayerDevice(PlayerDevice.Pad, slot)));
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
        "steamId" => (FirstSteamId + c.Player).ToString(CultureInfo.InvariantCulture),
        "photonAppId" => c.PhotonAppId ?? throw new InvalidOperationException("falta o código da Photon"),
        _ => throw new InvalidOperationException($"campo desconhecido: {field}"),
    };

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Opções de janela da Unity, opções do mod e valores simples. Fica de fora tudo que faria outro
    /// programa executar código ou gravar arquivo, como -c e -logFile. Mod novo exige mudar aqui.
    /// </summary>
    [GeneratedRegex("^(-popupwindow|-screen-(fullscreen|width|height)|-splitscreen-autotest|-players|-airport-only|--split-[a-z]+(=[^\\\\/:]*)?|[0-9]{1,5}|\\{[A-Za-z]+\\})\\z")]
    private static partial Regex ShapePattern();

    [GeneratedRegex("\\{([A-Za-z]+)\\}")] private static partial Regex FieldPattern();
}
