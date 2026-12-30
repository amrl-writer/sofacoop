using Avalonia.Media.Imaging;
using SofaCoop.Core.Games;
using SofaCoop.Platform.Diagnostics;
using SofaCoop.Sources;

namespace SofaCoop.App.Services;

public enum ArtKind
{
    /// <summary>Pôster em pé.</summary>
    Cover,

    /// <summary>Imagem larga, para o fundo.</summary>
    Hero,
}

/// <summary>
/// Imagens dos jogos: primeiro o que a Steam deste computador já baixou, depois o que já guardamos, depois a internet.
/// O projeto não distribui imagem de jogo.
/// </summary>
public sealed class CoverStore(string? steamFolder, string folder, CoverDownloader downloader, FileLog log)
{
    private const int MaxFiles = 3000;
    private const int MaxInMemory = 160;

    /// <summary>Quem está digitando troca de resultado a cada letra: só baixa o que ficar na tela.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(250);

    private readonly SemaphoreSlim _slots = new(6);
    private readonly Dictionary<(uint, ArtKind), Bitmap> _memory = [];
    private readonly Queue<(uint, ArtKind)> _order = [];

    /// <summary>O que já está na memória, sem esperar.</summary>
    public Bitmap? Peek(uint appId, ArtKind kind)
    {
        lock (_memory) return _memory.GetValueOrDefault((appId, kind));
    }

    public async Task<Bitmap?> LoadAsync(uint appId, GameEntry? entry, ArtKind kind, CancellationToken cancellation)
    {
        if (appId == 0) return null;
        if (Peek(appId, kind) is { } ready) return ready;
        try
        {
            return await Task.Run(() => ReadAsync(appId, kind == ArtKind.Cover ? entry?.Cover : entry?.Hero, kind, cancellation), cancellation).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>Apaga as imagens mais antigas quando juntam demais.</summary>
    public void Trim()
    {
        try
        {
            if (!Directory.Exists(folder)) return;
            foreach (var file in new DirectoryInfo(folder).GetFiles().OrderByDescending(f => f.LastWriteTimeUtc).Skip(MaxFiles)) file.Delete();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"imagens antigas não foram apagadas: {ex.Message}");
        }
    }

    private static string? FindInSteam(string? steam, uint appId, ArtKind kind)
    {
        if (steam is null) return null;
        string[] names = kind == ArtKind.Cover ? ["library_600x900.jpg", "library_capsule.jpg"] : ["library_hero.jpg"];
        var cache = Path.Combine(steam, "appcache", "librarycache");
        var old = Path.Combine(cache, $"{appId}_{names[0]}");
        if (File.Exists(old)) return old;
        var own = Path.Combine(cache, $"{appId}");
        return Directory.Exists(own) ? Directory.EnumerateFiles(own, "library_*.jpg", SearchOption.AllDirectories).FirstOrDefault(f => names.Contains(Path.GetFileName(f))) : null;
    }

    private async Task<Bitmap?> ReadAsync(uint appId, string? file, ArtKind kind, CancellationToken cancellation)
    {
        try
        {
            if (FindInSteam(steamFolder, appId, kind) is { } local && Decode(await File.ReadAllBytesAsync(local, cancellation).ConfigureAwait(false), kind) is { } known) return Remember(appId, kind, known);
            if (file is null) return null;
            var saved = Path.Combine(folder, $"{appId}-{file.Replace('/', '-')}");
            if (File.Exists(saved) && Decode(await File.ReadAllBytesAsync(saved, cancellation).ConfigureAwait(false), kind) is { } kept) return Remember(appId, kind, kept);

            await Task.Delay(Patience, cancellation).ConfigureAwait(false);
            await _slots.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                if (await downloader.GetAsync(appId, file, cancellation).ConfigureAwait(false) is not { } bytes || Decode(bytes, kind) is not { } fresh) return null;
                await SaveAsync(saved, bytes).ConfigureAwait(false);
                return Remember(appId, kind, fresh);
            }
            finally
            {
                _slots.Release();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"imagem de {appId} não foi lida: {ex.Message}");
            return null;
        }
    }

    /// <summary>Disco cheio não impede de mostrar a imagem que já chegou.</summary>
    private async Task SaveAsync(string path, byte[] bytes)
    {
        // Nome próprio por gravação: duas telas podem pedir a mesma imagem.
        var partial = $"{path}.{Guid.NewGuid():N}";
        try
        {
            Directory.CreateDirectory(folder);
            await File.WriteAllBytesAsync(partial, bytes).ConfigureAwait(false);
            File.Move(partial, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"imagem não foi guardada: {ex.Message}");
            try
            {
                File.Delete(partial);
            }
            catch (Exception left) when (left is IOException or UnauthorizedAccessException)
            {
                log.Write($"sobrou um pedaço de imagem: {left.Message}");
            }
        }
    }

    /// <returns>Nulo se não for uma imagem.</returns>
    private static Bitmap? Decode(byte[] bytes, ArtKind kind)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            return Bitmap.DecodeToWidth(stream, kind == ArtKind.Cover ? 400 : 1920);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    private Bitmap Remember(uint appId, ArtKind kind, Bitmap image)
    {
        // A imagem larga ocupa muito: só o pôster fica guardado.
        if (kind == ArtKind.Hero) return image;
        lock (_memory)
        {
            if (_memory.TryAdd((appId, kind), image)) _order.Enqueue((appId, kind));
            while (_memory.Count > MaxInMemory) _memory.Remove(_order.Dequeue());
        }

        return image;
    }
}
