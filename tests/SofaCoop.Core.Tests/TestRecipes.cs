using System.Text;
using System.Text.Json.Nodes;
using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Tests;

internal static class TestRecipes
{
    public static JsonObject Valid() => JsonNode.Parse("""
        {
          "schemaVersion": 1,
          "id": "jogo-falso",
          "game": { "name": "Jogo Falso", "steamAppId": 999, "executable": "Jogo.exe" },
          "mode": "native-splitscreen",
          "players": { "min": 2, "max": 4 },
          "testedGameBuilds": [],
          "status": "experimental",
          "launch": { "kind": "steam" },
          "packages": [
            {
              "id": "mod",
              "source": "thunderstore",
              "ref": "Autor/Mod_Falso/1.0.0",
              "author": "Autor",
              "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
              "sizeBytes": 10,
              "install": [{ "op": "extract", "from": "Pacote/", "to": "." }]
            }
          ]
        }
        """)!.AsObject();

    public static JsonObject Standalone()
    {
        var json = Valid();
        json["game"]!["steamAppId"] = 0;
        json["mode"] = "standalone";
        json["category"] = "free";
        json["screen"] = "together";
        json["launch"] = JsonNode.Parse("""{"kind":"modLauncher","path":"Jogo.exe"}""");
        return json;
    }

    public static Recipe Read(JsonNode json) => RecipeReader.Read(Encoding.UTF8.GetBytes(json.ToJsonString()));

    public static Recipe WithInstall(string operations, string prepare = "[]")
    {
        var json = Valid();
        json["prepare"] = JsonNode.Parse(prepare);
        json["packages"]![0]!["install"] = JsonNode.Parse(operations);
        return Read(json);
    }
}

internal sealed class FakePackage(params (string Path, string Text)[] files) : IPackageContents
{
    public IReadOnlyList<PackageEntry> Entries { get; } =
        files.Select(f => new PackageEntry(SafeRelativePath.Parse(f.Path), Encoding.UTF8.GetByteCount(f.Text))).ToList();

    public Stream Open(SafeRelativePath path) =>
        new MemoryStream(Encoding.UTF8.GetBytes(files.Single(f => SafeRelativePath.Parse(f.Path) == path).Text));
}

internal sealed class FakeGame(params (string Path, string Text)[] files) : IGameFiles
{
    private readonly Dictionary<SafeRelativePath, byte[]> _files =
        files.ToDictionary(f => SafeRelativePath.Parse(f.Path), f => Encoding.UTF8.GetBytes(f.Text));

    public bool FileExists(SafeRelativePath path) => _files.ContainsKey(path);

    public bool DirectoryExists(SafeRelativePath path) =>
        _files.Keys.Any(k => k.Value.StartsWith(path.Value + "/", StringComparison.OrdinalIgnoreCase));

    public byte[] ReadAllBytes(SafeRelativePath path) => _files[path];
}
