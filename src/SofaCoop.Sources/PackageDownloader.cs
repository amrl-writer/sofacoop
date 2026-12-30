using System.Net;
using System.Security.Cryptography;

namespace SofaCoop.Sources;

public enum DownloadFailure
{
    NotHttps,
    HostNotAllowed,
    TooManyRedirects,
    TooLarge,
    TimedOut,
    HashMismatch,
    NotFound,
    Network,
}

public sealed class DownloadException(DownloadFailure failure, string? detail = null, Exception? inner = null)
    : Exception($"{failure}: {detail}", inner)
{
    public DownloadFailure Failure { get; } = failure;
}

/// <summary>Baixa um arquivo só de domínios conhecidos e só o entrega se o hash bater.</summary>
public sealed class PackageDownloader : IDisposable
{
    private const int MaxRedirects = 5;

    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "thunderstore.io",
        "ccdn.thunderstore.io",
        "gcdn.thunderstore.io",
        "github.com",
        "codeload.github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
    };

    private readonly HttpClient _client;
    private readonly TimeSpan _timeout;

    /// <param name="handler">Não pode seguir redirecionamentos sozinho: cada salto é conferido aqui.</param>
    public PackageDownloader(HttpMessageHandler? handler = null, TimeSpan? timeout = null)
    {
        _client = new HttpClient(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(20) })
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        _client.DefaultRequestHeaders.UserAgent.ParseAdd($"SofaCoop/{typeof(PackageDownloader).Assembly.GetName().Version?.ToString(3)}");
        _timeout = timeout ?? TimeSpan.FromMinutes(30);
    }

    /// <param name="address">Endereço inicial.</param>
    /// <param name="destination">Só existe ao final se o arquivo estiver completo e conferido.</param>
    /// <param name="expectedSha256">Hash fixado na receita.</param>
    /// <param name="expectedBytes">Tamanho fixado na receita. Um byte a mais interrompe.</param>
    /// <param name="progress">De 0 a 1.</param>
    /// <param name="cancellation">Cancelado pela pessoa.</param>
    public async Task DownloadAsync(Uri address, string destination, string expectedSha256, long expectedBytes, IProgress<double>? progress, CancellationToken cancellation)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(_timeout);
        var partial = destination + ".part";
        try
        {
            using var response = await FollowAsync(address, limit.Token).ConfigureAwait(false);
            if (response.Content.Headers.ContentLength > expectedBytes) throw new DownloadException(DownloadFailure.TooLarge);
            var actual = await SaveAsync(response, partial, expectedBytes, progress, limit.Token).ConfigureAwait(false);
            if (!actual.Equals(expectedSha256, StringComparison.OrdinalIgnoreCase)) throw new DownloadException(DownloadFailure.HashMismatch, $"esperado {expectedSha256}, recebido {actual}");
            File.Move(partial, destination, overwrite: true);
        }
        catch (OperationCanceledException ex) when (!cancellation.IsCancellationRequested)
        {
            throw new DownloadException(DownloadFailure.TimedOut, inner: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new DownloadException(DownloadFailure.Network, ex.Message, ex);
        }
        catch (HttpIOException ex)
        {
            throw new DownloadException(DownloadFailure.Network, ex.Message, ex);
        }
        finally
        {
            File.Delete(partial);
        }
    }

    public void Dispose() => _client.Dispose();

    private async Task<HttpResponseMessage> FollowAsync(Uri address, CancellationToken cancellation)
    {
        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            if (address.Scheme != Uri.UriSchemeHttps) throw new DownloadException(DownloadFailure.NotHttps, address.Host);
            if (!AllowedHosts.Contains(address.IdnHost) || !address.IsDefaultPort || address.UserInfo.Length > 0) throw new DownloadException(DownloadFailure.HostNotAllowed, address.Host);

            var response = await _client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
            if (response.IsSuccessStatusCode) return response;

            using (response)
            {
                var status = response.StatusCode;
                if ((int)status is < 300 or >= 400 || response.Headers.Location is not { } location)
                {
                    var failure = status is HttpStatusCode.NotFound or HttpStatusCode.Gone ? DownloadFailure.NotFound : DownloadFailure.Network;
                    throw new DownloadException(failure, $"HTTP {(int)status}");
                }

                address = new Uri(address, location);
            }
        }

        throw new DownloadException(DownloadFailure.TooManyRedirects);
    }

    private static async Task<string> SaveAsync(HttpResponseMessage response, string path, long expectedBytes, IProgress<double>? progress, CancellationToken cancellation)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var input = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        await using var _ = input.ConfigureAwait(false);
        var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        await using var __ = output.ConfigureAwait(false);

        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellation).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > expectedBytes) throw new DownloadException(DownloadFailure.TooLarge);
            hash.AppendData(buffer, 0, read);
            await output.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false);
            progress?.Report((double)total / expectedBytes);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
