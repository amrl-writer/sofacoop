using System.Text;
using System.Text.Json.Nodes;
using NJsonSchema;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Tests;

/// <summary>Valida o catálogo do repositório. Roda no CI.</summary>
public class CatalogTests
{
    private static readonly string Catalog = FindCatalog();

    public static TheoryData<string> Recipes => new(Directory.GetFiles(Path.Combine(Catalog, "recipes"), "*.json").Select(p => Path.GetFileName(p)));

    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(Recipes))]
    public async Task Receita_passa_no_schema_e_no_leitor(string file)
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(Catalog, "recipes", file), TestContext.Current.CancellationToken);
        var schema = await LoadSchema();
        Assert.Empty(schema.Validate(Encoding.UTF8.GetString(bytes)));
        Assert.Equal(Path.GetFileNameWithoutExtension(file), RecipeReader.Read(bytes).Id);
    }

    [Fact]
    public async Task Schema_aceita_a_receita_valida_e_recusa_operacao_desconhecida()
    {
        var schema = await LoadSchema();
        var json = TestRecipes.Valid();
        Assert.Empty(schema.Validate(json.ToJsonString()));
        json["packages"]![0]!["install"] = JsonNode.Parse("""[{"op":"runScript","path":"x"}]""");
        Assert.NotEmpty(schema.Validate(json.ToJsonString()));
    }

    private static Task<JsonSchema> LoadSchema() =>
        JsonSchema.FromFileAsync(Path.Combine(Catalog, "schema", "recipe.schema.json"), TestContext.Current.CancellationToken);

    private static string FindCatalog()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "catalog", "schema"))) return Path.Combine(dir.FullName, "catalog");
        throw new DirectoryNotFoundException("catalog");
    }
}
