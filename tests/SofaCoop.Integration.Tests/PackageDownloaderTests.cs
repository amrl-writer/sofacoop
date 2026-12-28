using System.Net;
using System.Security.Cryptography;
using SofaCoop.Sources;

namespace SofaCoop.Integration.Tests;

public sealed class PackageDownloaderTests : IDisposable
{
    private static readonly Uri Start = new("https://thunderstore.io/package/download/A/B/1.0/");
    private static readonly byte[] Body = [1, 2, 3, 4, 5];
    private static readonly string Hash = Convert.ToHexStringLower(SHA256.HashData(Body));
    private readonly string _folder = Directory.CreateTempSubdirectory("sofacoop-testes-").FullName;

    private string Target => Path.Combine(_folder, "mod.zip");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Segue_redirecionamento_permitido_e_confere_o_hash()
    {
        var requested = new List<string>();
        await Download(r =>
        {
            requested.Add(r.RequestUri!.Host);
            Assert.StartsWith("SofaCoop/", r.Headers.UserAgent.ToString(), StringComparison.Ordinal);
            return r.RequestUri == Start ? Redirect("https://ccdn.thunderstore.io/x.zip") : Ok(Body);
        });
        Assert.Equal(["thunderstore.io", "ccdn.thunderstore.io"], requested);
        Assert.Equal(Body, await File.ReadAllBytesAsync(Target, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("https://site.ruim/x.zip", DownloadFailure.HostNotAllowed)]
    [InlineData("https://thunderstore.io.site.ruim/x.zip", DownloadFailure.HostNotAllowed)]
    [InlineData("https://thunderstore.io@site.ruim/x.zip", DownloadFailure.HostNotAllowed)]
    [InlineData("https://ccdn.thunderstore.io:8443/x.zip", DownloadFailure.HostNotAllowed)]
    [InlineData("http://ccdn.thunderstore.io/x.zip", DownloadFailure.NotHttps)]
    [InlineData("file:///C:/Windows/x.dll", DownloadFailure.NotHttps)]
    public Task Redirecionamento_para_fora_recusa_sem_pedir(string location, DownloadFailure expected) =>
        Fails(expected, r => r.RequestUri == Start ? Redirect(location) : throw new InvalidOperationException("não devia pedir"));

    [Fact]
    public Task Redirecionamento_sem_fim_recusa() => Fails(DownloadFailure.TooManyRedirects, _ => Redirect(Start.AbsoluteUri));

    [Fact]
    public Task Hash_errado_recusa() => Fails(DownloadFailure.HashMismatch, _ => Ok([1, 2, 3, 4, 6]));

    [Fact]
    public Task Arquivo_cortado_recusa() => Fails(DownloadFailure.HashMismatch, _ => Ok([1, 2, 3]));

    [Fact]
    public Task Maior_que_o_previsto_recusa_pelo_cabecalho() => Fails(DownloadFailure.TooLarge, _ => Ok(new byte[6]));

    [Fact]
    public Task Maior_que_o_previsto_recusa_sem_cabecalho() => Fails(DownloadFailure.TooLarge, _ =>
    {
        var response = Ok(new byte[100_000]);
        response.Content.Headers.ContentLength = null;
        response.Content = new StreamContent(new UnknownLengthStream(new byte[100_000]));
        return response;
    });

    [Fact]
    public Task Link_quebrado_avisa() => Fails(DownloadFailure.NotFound, _ => new HttpResponseMessage(HttpStatusCode.NotFound));

    [Fact]
    public Task Erro_do_servidor_avisa() => Fails(DownloadFailure.Network, _ => new HttpResponseMessage(HttpStatusCode.BadGateway));

    [Fact]
    public Task Sem_rede_avisa() => Fails(DownloadFailure.Network, _ => throw new HttpRequestException("sem rede"));

    [Fact]
    public async Task Demora_demais_desiste()
    {
        using var downloader = new PackageDownloader(new FakeHandler(null), TimeSpan.FromMilliseconds(50));
        var error = await Assert.ThrowsAsync<DownloadException>(() => downloader.DownloadAsync(Start, Target, Hash, 5, null, TestContext.Current.CancellationToken));
        Assert.Equal(DownloadFailure.TimedOut, error.Failure);
    }

    [Fact]
    public async Task Cancelado_pela_pessoa_nao_vira_erro_de_rede()
    {
        using var cancel = new CancellationTokenSource(50);
        using var downloader = new PackageDownloader(new FakeHandler(null));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => downloader.DownloadAsync(Start, Target, Hash, 5, null, cancel.Token));
    }

    private async Task Fails(DownloadFailure expected, Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var error = await Assert.ThrowsAsync<DownloadException>(() => Download(respond));
        Assert.Equal(expected, error.Failure);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    private async Task Download(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        using var downloader = new PackageDownloader(new FakeHandler(respond));
        await downloader.DownloadAsync(Start, Target, Hash, Body.Length, null, TestContext.Current.CancellationToken);
    }

    private static HttpResponseMessage Ok(byte[] body) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };

    private static HttpResponseMessage Redirect(string to)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Found);
        response.Headers.Location = new Uri(to);
        return response;
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage>? respond) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (respond is null) await Task.Delay(Timeout.Infinite, cancellationToken);
            return respond!(request);
        }
    }

    private sealed class UnknownLengthStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
    }
}
