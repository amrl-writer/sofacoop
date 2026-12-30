using SofaCoop.Core;

namespace SofaCoop.Platform.Isolation;

/// <summary>
/// Escreve o nome do jogador para quem só tem controle. Segurar os dois analógicos apertados, por um instante, é um
/// gesto que ninguém faz sem querer. As letras vão pelo teclado daquela cópia, que as outras não enxergam.
/// </summary>
internal sealed class NameTyper(string name, KeyboardFeed keyboard)
{
    private const PadButtons Gesture = PadButtons.LeftThumb | PadButtons.RightThumb;
    private const long HoldMs = 700;
    private const int LongestName = 16;
    private long? _since;
    private bool _done;

    public void Update(PadButtons buttons, long nowMs)
    {
        if ((buttons & Gesture) != Gesture)
        {
            (_since, _done) = (null, false);
            return;
        }

        _since ??= nowMs;
        if (_done || nowMs - _since < HoldMs) return;
        _done = true;
        foreach (var input in Keys(name)) keyboard.Write(input, 0);
    }

    /// <summary>Apaga o que houver e escreve. Só letras sem acento, números e espaço, que estão no mesmo lugar em qualquer teclado do Brasil ou dos EUA.</summary>
    internal static IEnumerable<InputEvent> Keys(string name)
    {
        const ushort erase = 8;
        const ushort shift = 0x10;
        for (var i = 0; i < LongestName; i++)
            foreach (var input in Tap(erase, 0x0E)) yield return input;
        foreach (var letter in name)
        {
            var code = char.ToUpperInvariant(letter);
            if (code is not (' ' or (>= 'A' and <= 'Z') or (>= '0' and <= '9'))) continue;
            var upper = char.IsAsciiLetterUpper(letter);
            if (upper) yield return InputEvent.Key(shift, 0x2A, 0);
            foreach (var input in Tap(code, Scan(code))) yield return input;
            if (upper) yield return InputEvent.Key(shift, 0x2A, InputEvent.Released);
        }

        static IEnumerable<InputEvent> Tap(ushort code, ushort scan) => [InputEvent.Key(code, scan, 0), InputEvent.Key(code, scan, InputEvent.Released)];
    }

    private static ushort Scan(char key)
    {
        foreach (var (row, first) in new[] { ("1234567890", 0x02), ("QWERTYUIOP", 0x10), ("ASDFGHJKL", 0x1E), ("ZXCVBNM", 0x2C) })
            if (row.IndexOf(key, StringComparison.Ordinal) is >= 0 and var at) return (ushort)(first + at);
        return 0x39;
    }
}
