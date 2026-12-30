using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using SofaCoop.Core;
using SofaCoop.Core.Launch;
using SofaCoop.Platform.Isolation;
using SofaCoop.Platform.Steam;

namespace SofaCoop.Integration.Tests;

/// <summary>Abre cópias de verdade de um programa de teste, com a DLL de verdade. A janela dele fica fora da tela.</summary>
public sealed partial class IsolationTests : IDisposable
{
    private const int NotConnected = 1167;
    private static readonly string Target = Path.Combine(AppContext.BaseDirectory, "test_target.exe");
    private readonly Sandbox _box = new();
    private readonly List<Process> _open = [];
    private volatile IReadOnlyList<PadState> _pads = [];

    private string Executable => _box.At("test_target.exe");

    public void Dispose()
    {
        File.WriteAllText(_box.At("fim"), "");
        foreach (var process in _open)
        {
            if (!process.WaitForExit(5000)) process.Kill();
            process.WaitForExit();
            process.Dispose();
        }

        _box.Dispose();
    }

    [Fact]
    public async Task Cada_copia_so_recebe_o_aparelho_do_dono_dela()
    {
        NeedsDll();
        _pads = [new(0, PadButtons.A, 1, 0) { Id = "um", LeftTrigger = 1 }, new(1, PadButtons.B, 0, -1, PlayStation: true) { Id = "dois", RightX = -1, RightTrigger = 0.2 }];
        GameCopy[] copies = [Copy(1, 0, "--poll-xinput"), Copy(2, 1, "--poll-xinput"), Copy(3, null, "--kbm --rawinput --dinput --inject-real"), Copy(4, 0, "--kbm --rawinput --dinput --inject-real")];
        using (var isolation = InputIsolation.TryCreate(copies, () => _pads)!)
        {
            Assert.NotNull(isolation);
            foreach (var copy in copies) Assert.Null(await OpenAsync(isolation, copy));

            // Controle: cada um vê só o próprio, e como o primeiro.
            await Until(1, r => Pad(r, "buttons") == 0x1000 && Pad(r, "lx") == 32767 && Pad(r, "lt") == 255 && Pad(r, "rt") == 0);
            await Until(2, r => Pad(r, "buttons") == 0x2000 && Pad(r, "ly") == -32768 && Pad(r, "rx") == -32768 && Pad(r, "lt") == 0 && Pad(r, "rt") == 51);
            foreach (var player in new[] { 1, 2 })
                Assert.All(Result(player).GetProperty("pads").EnumerateArray().Skip(1), p => Assert.Equal(NotConnected, p.GetProperty("get_state").GetInt32()));

            // Só o jogador 2 aperta outra coisa.
            var before = Pad(Result(1), "packet");
            _pads = [_pads[0], _pads[1] with { Buttons = PadButtons.Y }];
            await Until(2, r => Pad(r, "buttons") == 0x8000);
            await Task.Delay(100, TestContext.Current.CancellationToken);
            Assert.Equal((0x1000, before), (Pad(Result(1), "buttons"), Pad(Result(1), "packet")));

            // Quem usa teclado não vê controle nenhum.
            await Until(3, r => r.TryGetProperty("state", out var s) && s.GetProperty("xinput_buttons").EnumerateArray().All(b => b.GetInt32() == -1));
            await Until(4, r => r.TryGetProperty("state", out var s) && s.GetProperty("xinput_buttons")[0].GetInt32() == 0x1000);

            // O teclado e o mouse do dono chegam a ele por todos os caminhos, e a mais ninguém.
            isolation.Keyboard!.Write(InputEvent.Key('A', 0x1E, 0), 0);
            isolation.Keyboard.Write(InputEvent.Mouse(1, 0, 7, 3), 0);
            await Until(3, r => r.GetProperty("state").GetProperty("async_a").GetInt32() != 0 && r.GetProperty("state").GetProperty("lbutton").GetInt32() != 0
                && r.GetProperty("dinput").GetProperty("kbd_a_ever").GetBoolean() && r.GetProperty("dinput").GetProperty("mouse_dx").GetInt32() == 7);
            await Task.Delay(300, TestContext.Current.CancellationToken);
            var other = Result(4);
            Assert.Equal((0, 0, false, 0, 0), (other.GetProperty("state").GetProperty("async_a").GetInt32(), other.GetProperty("state").GetProperty("lbutton").GetInt32(),
                other.GetProperty("dinput").GetProperty("kbd_a_ever").GetBoolean(), other.GetProperty("dinput").GetProperty("mouse_dx").GetInt32(), other.GetProperty("dinput").GetProperty("mouse_buttons").GetInt32()));

            // O que o Windows entregaria do teclado e do mouse do computador não passa em nenhuma das duas.
            foreach (var player in new[] { 3, 4 })
            {
                var log = Result(player).GetProperty("log").EnumerateArray().Select(l => l.GetString()!).ToList();
                TestContext.Current.TestOutputHelper!.WriteLine($"{player}: {string.Join(" | ", log)}");
                Assert.Contains("INJECTED", log);
                // Sem a DLL, o mesmo programa registra KD, KU e CH (teclado), MM, LD e WH (mouse) e RAW logo depois de INJECTED.
                var leaked = log.Where(l => l.Contains("vk=90", StringComparison.Ordinal) || l.StartsWith("CH 122", StringComparison.Ordinal) || l.StartsWith("MM 5,6", StringComparison.Ordinal) || l.StartsWith("LD 7,8", StringComparison.Ordinal) || l.StartsWith("WH", StringComparison.Ordinal) || l.StartsWith("RAWFAIL", StringComparison.Ordinal));
                Assert.Empty(leaked);
                if (player == 4) Assert.DoesNotContain(log, l => l[..2] is "KD" or "KU" or "CH" or "LD" or "WH");
            }

            // Controle que cai vira parado, sem sumir do jogo.
            _pads = [_pads[1]];
            await Until(1, r => Pad(r, "get_state") == 0 && Pad(r, "buttons") == 0 && Pad(r, "lx") == 0);
            Close();
        }

        Assert.Empty(Directory.GetFiles(_box.GamePath, "*.dll").Select(Path.GetFileName).Except(["winhttp.dll"]));
    }

    /// <summary>Alguns jogos leem o controle por um complemento que traz a DLL do Windows junto.</summary>
    [Fact]
    public async Task Controle_lido_por_um_complemento_do_jogo_tambem_fica_isolado()
    {
        NeedsDll();
        File.Copy(Path.Combine(AppContext.BaseDirectory, "xinputplugin.dll"), _box.At("xinputplugin.dll"));
        _pads = [new(0, PadButtons.A, 0, 0) { Id = "um" }, new(1, PadButtons.B, 0, 0) { Id = "dois" }];
        GameCopy[] copies = [Copy(1, 0, "--xinput plugin"), Copy(2, 1, "--xinput plugin")];
        using var isolation = InputIsolation.TryCreate(copies, () => _pads)!;
        foreach (var copy in copies) Assert.Null(await OpenAsync(isolation, copy));
        // É a primeira leitura do jogo: o isolamento já tem de estar pronto.
        Assert.Equal(0x1000, Result(1).GetProperty("xinput").GetProperty("pads")[0].GetProperty("buttons").GetInt32());
        Assert.Equal(0x2000, Result(2).GetProperty("xinput").GetProperty("pads")[0].GetProperty("buttons").GetInt32());
        Close();
    }

    [Fact]
    public async Task Lancador_abre_confere_e_limpa_no_fim()
    {
        NeedsDll();
        _pads = [new(0, PadButtons.A, 0, 0) { Id = "um" }];
        var limit = TimeSpan.FromMilliseconds(300);
        var closed = await InstanceLauncher.StartAsync([Copy(1, 0, "--poll-xinput"), Copy(2, null, "--poll-xinput")], () => _pads, limit, limit, limit);
        await Until(1, r => Pad(r, "buttons") == 0x1000);
        await Until(2, r => Pad(r, "get_state") == NotConnected);
        Assert.False(closed.IsCompleted);
        File.WriteAllText(_box.At("fim"), "");
        await closed.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        Assert.Equal(["winhttp.dll"], Directory.GetFiles(_box.GamePath, "*.dll").Select(Path.GetFileName));
    }

    [Fact]
    public async Task Copia_sem_isolamento_derruba_todas()
    {
        NeedsDll();
        GameCopy[] copies = [Copy(1, 0, "--poll-xinput"), Copy(2, 1, "--poll-xinput")];
        using var isolation = InputIsolation.TryCreate(copies, () => _pads)!;
        copies[1].Start.Environment.Remove("COUCHLINK_HOOK_CONFIG");
        var wait = TimeSpan.FromMilliseconds(200);
        var failed = await Assert.ThrowsAsync<LaunchException>(() => InstanceLauncher.OpenAsync(copies, p => isolation.FindProblemAsync(p, TimeSpan.FromSeconds(2)), wait, wait, wait));
        Assert.Equal(LaunchFailure.NotIsolated, failed.Failure);
        Assert.DoesNotContain(Process.GetProcessesByName("test_target"), p => !p.HasExited && p.MainModule?.FileName.StartsWith(_box.GamePath, StringComparison.OrdinalIgnoreCase) == true);
    }

    [Fact]
    public void Dll_de_outro_mod_fica_como_esta_e_a_nossa_sai()
    {
        NeedsDll();
        File.Copy(Target, Executable);
        var path = StandIn.Install(Executable);
        Assert.Equal(_box.At("dinput8.dll"), path);
        // Uma que sobrou de antes é trocada.
        Assert.Equal(path, StandIn.Install(Executable));
        InstanceLauncher.CleanUp(Executable);
        Assert.False(File.Exists(path));

        _box.Put("dinput8.dll", "de outro mod");
        Assert.Null(StandIn.Install(Executable));
        InstanceLauncher.CleanUp(Executable);
        Assert.Equal("de outro mod", File.ReadAllText(_box.At("dinput8.dll")));
        Assert.Null(StandIn.Install(_box.At("Jogo.exe")));
    }

    [Theory]
    [InlineData("{\"ok\":true,\"hooks\":{\"xinput\":true,\"feed\":true,\"focus\":true,\"kbm\":true,\"pads\":true},\"notes\":[\"xinput1_4.dll\"]}", true)]
    [InlineData("{\"ok\":true,\"hooks\":{\"xinput\":true,\"feed\":true,\"focus\":true,\"kbm\":false,\"pads\":true},\"notes\":[]}", false)]
    [InlineData("{\"ok\":true,\"hooks\":{\"xinput\":true,\"feed\":true,\"focus\":true,\"kbm\":true},\"notes\":[]}", false)]
    [InlineData("{\"ok\":true,\"hooks\":{\"xinput\":true,\"feed\":true,\"focus\":true,\"kbm\":true,\"pads\":true},\"notes\":[\"hook failed: GetCursorPos (x)\"]}", false)]
    [InlineData("{\"ok\":true,\"hooks\":{\"xinput\":true,\"feed\":true,\"focus\":true,\"kbm\":true,\"pads\":true},\"notes\":[\"xinput: no free slot for x\"]}", false)]
    [InlineData("{\"ok\":false,\"error\":\"x\"}", false)]
    [InlineData("nada", false)]
    [InlineData("[]", false)]
    public void Resposta_que_nao_e_um_sim_completo_vale_nao(string answer, bool isolated) => Assert.Equal(isolated, IsolationCheck.Judge(answer) is null);

    [Fact]
    public void Trocar_de_janela_solta_o_que_estava_apertado()
    {
        var held = new HeldInput();
        held.Track(InputEvent.Key('W', 0x11, 0));
        held.Track(InputEvent.Key('W', 0x11, 0));
        held.Track(InputEvent.Key('Q', 0x10, 0));
        held.Track(InputEvent.Key('Q', 0x10, InputEvent.Released));
        held.Track(InputEvent.Mouse(0x0001, 0, 0, 0));
        held.Track(InputEvent.Mouse(0x0004, 0, 0, 0));
        held.Track(InputEvent.Mouse(0x0008, 0, 0, 0));
        held.Track(InputEvent.Mouse(0x0100, 0, 0, 0));
        // Soltar o Ctrl da direita não solta o da esquerda.
        held.Track(InputEvent.Key(0x11, 0x1D, 0));
        held.Track(InputEvent.Key(0x11, 0x1D, 2));
        held.Track(InputEvent.Key(0x11, 0x1D, 3));
        Assert.Equal([InputEvent.Key('W', 0x11, InputEvent.Released), InputEvent.Mouse(0x0002, 0, 0, 0), InputEvent.Mouse(0x0200, 0, 0, 0), InputEvent.Key(0x11, 0x1D, InputEvent.Released)], held.ReleaseAll());
        Assert.True(held.IsEmpty);
    }

    [Fact]
    public void Nome_so_sai_com_os_dois_analogicos_segurados_e_uma_vez()
    {
        using var mine = new KeyboardFeed();
        var typer = new NameTyper("Jogador 2", mine);
        const PadButtons both = PadButtons.LeftThumb | PadButtons.RightThumb;
        typer.Update(both, 1000);
        typer.Update(both, 1600);
        // Soltou antes da hora: começa de novo.
        typer.Update(PadButtons.LeftThumb, 1650);
        typer.Update(both, 1700);
        typer.Update(both, 2300);
        Assert.Empty(mine.Written());
        typer.Update(both, 2500);
        typer.Update(both, 9000);
        var typed = mine.Written().Where(e => (e.Flags & 1) == 0).Select(e => (int)e.Code).ToList();
        Assert.Equal(Enumerable.Repeat(8, 16), typed.Take(16));
        Assert.Equal([0x10, 'J', 'O', 'G', 'A', 'D', 'O', 'R', ' ', '2'], typed.Skip(16));
        Assert.Equal(2, mine.Written().Count(e => e.Code == 0x10));
        Assert.Empty(NameTyper.Keys("é!").Skip(32));
    }

    [Fact]
    public async Task Cada_pasta_de_jogo_recebe_e_perde_a_propria_dll()
    {
        NeedsDll();
        _pads = [new(0, PadButtons.A, 0, 0) { Id = "um" }, new(1, PadButtons.B, 0, 0) { Id = "dois" }];
        GameCopy InFolder(int player)
        {
            var exe = _box.At($"{player}/{Path.GetFileName(Executable)}");
            Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
            File.Copy(Target, exe);
            var copy = Copy(player, player - 1, "--poll-xinput");
            copy.Start.FileName = exe;
            copy.Start.WorkingDirectory = Path.GetDirectoryName(exe)!;
            return copy with { Executable = exe };
        }

        GameCopy[] copies = [InFolder(1), InFolder(2)];
        using (var isolation = InputIsolation.TryCreate(copies, () => _pads)!)
        {
            Assert.All(new[] { "1", "2" }, p => Assert.Single(Directory.GetFiles(_box.At(p), "*.dll")));
            foreach (var copy in copies) Assert.Null(await OpenAsync(isolation, copy));
            await Until(1, r => Pad(r, "buttons") == 0x1000);
            await Until(2, r => Pad(r, "buttons") == 0x2000);
            Close();
        }

        Assert.All(new[] { "1", "2" }, p => Assert.Empty(Directory.GetFiles(_box.At(p), "*.dll")));
    }

    /// <summary>Aperta uma tecla que não existe em teclado nenhum e não faz nada no Windows.</summary>
    [Fact]
    public async Task Tecla_do_computador_so_entra_com_um_jogo_na_frente()
    {
        const ushort unused = 0xE8;
        using var feed = new KeyboardFeed();
        var inFront = false;
        using var keyboard = new RawKeyboard(feed, () => inFront);
        if (!Press(unused, 0)) Assert.Skip("o Windows não aceitou a tecla de teste");
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(feed.Written(), e => e.Code == unused);

        inFront = true;
        Press(unused, 0);
        var limit = Stopwatch.StartNew();
        while (!feed.Written().Any(e => e.Code == unused) && limit.Elapsed < TimeSpan.FromSeconds(5)) await Task.Delay(20, TestContext.Current.CancellationToken);
        if (!feed.Written().Any(e => e.Code == unused)) Assert.Skip("esta sessão do Windows não entrega teclado bruto");
        // Trocou de janela com a tecla ainda apertada.
        inFront = false;
        keyboard.ReleaseIfAway();
        Assert.Equal(InputEvent.Released, feed.Written().Last(e => e.Code == unused).Flags & 1);
        Press(unused, 2);
    }

    private static void NeedsDll()
    {
        if (StandIn.Available && File.Exists(Target)) return;
        // No CI ela sempre existe: pular ali esconderia uma falha.
        Assert.Null(Environment.GetEnvironmentVariable("CI"));
        Assert.Skip("falta artifacts/isolamento, que vem do CI");
    }

    private GameCopy Copy(int player, int? slot, string arguments)
    {
        if (!File.Exists(Executable)) File.Copy(Target, Executable);
        var start = new ProcessStartInfo(Executable, $"--out \"{_box.At($"{player}.json")}\" --wait-file \"{_box.At("fim")}\" --timeout-ms 40000 {(arguments.Contains("poll", StringComparison.Ordinal) ? "--xinput 1_4" : "--xinput none")} {arguments}")
        {
            UseShellExecute = false,
            WorkingDirectory = _box.GamePath,
        };
        return new GameCopy(start, new PlayerDevice(slot is null ? PlayerDevice.Keyboard : PlayerDevice.Pad, slot));
    }

    private async Task<string?> OpenAsync(InputIsolation isolation, GameCopy copy)
    {
        var process = Process.Start(copy.Start)!;
        _open.Add(process);
        return await isolation.FindProblemAsync(process, TimeSpan.FromSeconds(15));
    }

    private void Close()
    {
        File.WriteAllText(_box.At("fim"), "");
        foreach (var process in _open) process.WaitForExit(10000);
    }

    /// <summary>O primeiro relatório do programa ainda não tem os controles.</summary>
    private static int Pad(JsonElement result, string field) =>
        result.TryGetProperty("pads", out var pads) && pads.ValueKind == JsonValueKind.Array ? pads[0].GetProperty(field).GetInt32() : int.MinValue;

    private JsonElement Result(int player)
    {
        for (var i = 0; ; i++)
        {
            try
            {
                using var file = new FileStream(_box.At($"{player}.json"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var json = JsonDocument.Parse(file);
                return json.RootElement.Clone();
            }
            catch (Exception ex) when (i < 200 && ex is IOException or UnauthorizedAccessException or JsonException)
            {
                Thread.Sleep(50);
            }
        }
    }

    private async Task Until(int player, Func<JsonElement, bool> condition)
    {
        var limit = Stopwatch.StartNew();
        while (!condition(Result(player)))
        {
            if (limit.Elapsed > TimeSpan.FromSeconds(10)) Assert.Fail($"jogador {player}: {Result(player)}");
            await Task.Delay(30, TestContext.Current.CancellationToken);
        }
    }

    private static bool Press(ushort key, uint flags)
    {
        var input = new KeyInput { Type = 1, Key = key, Flags = flags };
        return SendInput(1, in input, Marshal.SizeOf<KeyInput>()) == 1;
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct KeyInput
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public uint Flags;
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint SendInput(uint count, in KeyInput input, int size);
}
