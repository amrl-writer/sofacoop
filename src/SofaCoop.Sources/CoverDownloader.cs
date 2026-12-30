namespace SofaCoop.Sources;

/// <summary>Busca imagem de jogo no servidor de imagens da Steam, e em nenhum outro (ADR 0014).</summary>
public sealed class CoverDownloader : IDisposable
{
    private const int MaxBytes = 4 * 1024 * 1024;
    private const string Root = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/";
    private readonly HttpClient _client;

    /// <param name="handler">Não pode seguir redirecionamento: a imagem está no endereço pedido ou não está.</param>
    public CoverDownloader(HttpMessageHandler? handler = null)
    {
        _client = new HttpClient(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(10) })
        {
            Timeout = TimeSpan.FromSeconds(20),
            MaxResponseContentBufferSize = MaxBytes,
        };
        _client.DefaultRequestHeaders.UserAgent.ParseAdd("SofaCoop");
    }

    /// <param name="appId">Número do jogo na Steam.</param>
    /// <param name="file">Nome conferido por <see cref="Core.Games.GameList"/>.</param>
    /// <param name="cancellation">A pessoa já saiu da tela.</param>
    /// <returns>Nulo se não existe ou se a internet falhou: imagem que falta não é erro.</returns>
    public async Task<byte[]?> GetAsync(uint appId, string file, CancellationToken cancellation)
    {
        try
        {
            using var response = await _client.GetAsync(new Uri($"{Root}{appId}/{file}"), cancellation).ConfigureAwait(false);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync(cancellation).ConfigureAwait(false) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException || (ex is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            return null;
        }
    }

    public void Dispose() => _client.Dispose();
}
