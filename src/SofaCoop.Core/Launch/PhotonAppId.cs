using System.Diagnostics.CodeAnalysis;

namespace SofaCoop.Core.Launch;

/// <summary>Reconhece o código de aplicativo da Photon num texto copiado.</summary>
public static class PhotonAppId
{
    /// <summary>Só aceita o texto que é o código e nada mais: um GUID solto no meio de outra coisa não serve.</summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out string? appId)
    {
        appId = Guid.TryParseExact(text?.Trim(), "D", out var id) && id != Guid.Empty ? id.ToString("D") : null;
        return appId is not null;
    }
}
