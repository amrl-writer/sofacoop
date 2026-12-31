using System.Text.Json;
using SofaCoop.Core.Launch;

namespace SofaCoop.App.Services;

public sealed class AppSettings
{
    public bool FullScreen { get; set; } = true;

    /// <summary>Pastas apontadas pela pessoa, por App ID.</summary>
    public Dictionary<uint, string> GameFolders { get; init => field = value ?? []; } = [];

    /// <summary>Divisão da tela escolhida em cada receita. Sem escolha, vale a do mod.</summary>
    public Dictionary<string, SplitLayout> Layouts { get; init => field = value ?? []; } = [];

    /// <summary>Resultado do teste automático de cada receita, com a versão de tudo que foi testado.</summary>
    public Dictionary<string, string> SelfTests { get; init => field = value ?? []; } = [];

    /// <summary>Joy-Cons que já estiveram aqui: voltam sem SYNC. Fica só neste computador.</summary>
    public HashSet<string> JoyCons { get; init => field = value ?? []; } = [];

    /// <summary>Código gratuito da pessoa na Photon. Identifica o aplicativo dela; não é senha.</summary>
    public string? PhotonAppId { get; set; }

    public static AppSettings Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings() : new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Preferência ilegível não impede de jogar; volta ao padrão.
            return new AppSettings();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
