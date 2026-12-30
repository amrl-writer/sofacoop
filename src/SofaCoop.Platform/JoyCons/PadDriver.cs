using System.ComponentModel;
using System.Diagnostics;
using SofaCoop.Platform.Files;

namespace SofaCoop.Platform.JoyCons;

public enum DriverFailure
{
    DriverRefused,
    DriverFailed,
    DriverNeedsRestart,
}

public sealed class DriverException(DriverFailure failure, string? detail = null, Exception? inner = null) : Exception($"{failure}: {detail}", inner)
{
    public DriverFailure Failure { get; } = failure;
}

/// <summary>
/// O ViGEmBus, componente assinado que cria controles de Xbox no Windows. Baixado da página do autor, com hash fixo.
/// Instalar exige a permissão de administrador, que o Windows pede à pessoa.
/// </summary>
public static class PadDriver
{
    public const string FileName = "ViGEmBus_1.22.0_x64_x86_arm64.exe";
    public const string Sha256 = "89220a7865076b342892f98865f3499fb7c4cfd673159e89d352c360fd014c6a";
    public const long SizeBytes = 6_278_576;
    public static readonly Uri Address = new("https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/" + FileName);

    private const int RefusedByPerson = 1223;
    private const int CancelledSetup = 1602;
    private const int NeedsRestart = 3010;
    private const int RestartStarted = 1641;

    /// <param name="installer">Arquivo baixado.</param>
    /// <param name="run">Abre o programa como administrador e devolve o código de saída.</param>
    public static async Task InstallAsync(string installer, Func<ProcessStartInfo, Task<int>>? run = null)
    {
        // Aberto até o fim: ninguém troca o arquivo entre a conferência e a permissão de administrador.
        using var held = new FileStream(installer, FileMode.Open, FileAccess.Read, FileShare.Read);
        var actual = await Task.Run(() => FileHash.Compute(held)).ConfigureAwait(false);
        if (!actual.Equals(Sha256, StringComparison.OrdinalIgnoreCase)) throw new HashMismatchException(Sha256, actual);
        int code;
        try
        {
            code = await (run ?? RunAsync)(new ProcessStartInfo(installer, "/exenoui /qn /norestart") { UseShellExecute = true, Verb = "runas" }).ConfigureAwait(false);
        }
        catch (Win32Exception ex)
        {
            throw new DriverException(ex.NativeErrorCode == RefusedByPerson ? DriverFailure.DriverRefused : DriverFailure.DriverFailed, ex.Message, ex);
        }

        if (code == 0) return;
        throw new DriverException(code switch
        {
            RefusedByPerson or CancelledSetup => DriverFailure.DriverRefused,
            NeedsRestart or RestartStarted => DriverFailure.DriverNeedsRestart,
            _ => DriverFailure.DriverFailed,
        }, $"código {code}");
    }

    private static async Task<int> RunAsync(ProcessStartInfo start)
    {
        using var setup = Process.Start(start) ?? throw new Win32Exception("o instalador não abriu");
        await setup.WaitForExitAsync().ConfigureAwait(false);
        return setup.ExitCode;
    }
}
