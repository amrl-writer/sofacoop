using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace SofaCoop.Platform.Isolation;

/// <summary>Pergunta à cópia aberta se o isolamento está valendo. Sem resposta, vale "não".</summary>
internal static class IsolationCheck
{
    private static readonly string[] Needed = ["xinput", "feed", "focus", "kbm", "pads"];
    private static readonly byte[] Question = "{\"cmd\":\"status\"}\n"u8.ToArray();

    /// <returns>Nulo quando está tudo isolado; senão, o motivo.</returns>
    public static async Task<string?> FindProblemAsync(Process copy, TimeSpan timeout)
    {
        var limit = Stopwatch.StartNew();
        while (limit.Elapsed < timeout && !copy.HasExited)
        {
            try
            {
                using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await using var pipe = new NamedPipeClientStream(".", $"couchlink-hook-{copy.Id}", PipeDirection.InOut, PipeOptions.Asynchronous);
                await pipe.ConnectAsync(200, stop.Token).ConfigureAwait(false);
                await pipe.WriteAsync(Question, stop.Token).ConfigureAwait(false);
                using var reader = new StreamReader(pipe, Encoding.UTF8);
                return await reader.ReadLineAsync(stop.Token).ConfigureAwait(false) is { } answer ? Judge(answer) : "resposta vazia";
            }
            catch (Exception ex) when (ex is TimeoutException or IOException or OperationCanceledException)
            {
                // O Windows ainda está carregando o jogo.
                await Task.Delay(50).ConfigureAwait(false);
            }
        }

        return copy.HasExited ? "a cópia fechou" : "a cópia abriu sem a DLL";
    }

    internal static string? Judge(string answer)
    {
        try
        {
            using var status = JsonDocument.Parse(answer);
            var root = status.RootElement;
            if (!root.GetProperty("ok").GetBoolean()) return "a DLL recusou";
            var hooks = root.GetProperty("hooks");
            if (Array.Find(Needed, n => !hooks.GetProperty(n).GetBoolean()) is { } missing) return $"sem {missing}";
            // Um item pode constar como ativo com uma das partes falhando. A falha só aparece nas anotações.
            return root.GetProperty("notes").EnumerateArray().Select(n => n.GetString() ?? "").FirstOrDefault(n => n.Contains("failed", StringComparison.OrdinalIgnoreCase) || n.Contains("no free slot", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return "resposta desconhecida";
        }
    }
}
