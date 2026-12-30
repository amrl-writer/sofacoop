using System.Text;
using System.Text.Json.Nodes;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Tests;

public class RecipeReaderTests
{
    [Fact]
    public void Read_receita_valida_preenche_os_campos()
    {
        var recipe = TestRecipes.Read(TestRecipes.Valid());
        Assert.Equal("jogo-falso", recipe.Id);
        Assert.Equal(RecipeStatus.Experimental, recipe.Status);
        var extract = Assert.IsType<ExtractOperation>(Assert.Single(recipe.Packages[0].Install));
        Assert.Equal("Pacote", extract.From.Value);
        Assert.Equal(SafeRelativePath.Root, extract.To);
    }

    [Theory]
    [InlineData("""{"op":"runScript","path":"x.ps1"}""")]
    [InlineData("""{"op":"exec","command":"cmd /c calc"}""")]
    [InlineData("""{"path":"x"}""")]
    [InlineData("""{"op":"extract","from":"a","to":"b","then":"calc.exe"}""")]
    [InlineData("""{"op":"extract","from":"a","to":"../fora"}""")]
    [InlineData("""{"op":"extract","from":"a","to":"C:/Windows"}""")]
    [InlineData("""{"op":"copy","from":".","to":"x"}""")]
    [InlineData("""{"op":"copy","from":"x","to":"."}""")]
    [InlineData("""{"op":"copy","from":null,"to":"x"}""")]
    [InlineData("""{"op":"writeIni","file":"a.ini","section":"s","key":"k","value":"v\n[outra]"}""")]
    [InlineData("""{"op":"writeIni","file":"a.ini","section":"s]","key":"k","value":"v"}""")]
    [InlineData("""{"op":"writeIni","file":"a.ini","section":"s","key":"k=x","value":"v"}""")]
    [InlineData("""{"op":"writeIni","file":"a.ini","section":"s","key":"","value":"v"}""")]
    [InlineData("""{"op":"writeJson","file":"a.json","path":[],"value":1}""")]
    [InlineData("""{"op":"writeJson","file":"a.json","path":["a"],"value":{"b":1}}""")]
    [InlineData("""{"op":"conflictFile","path":"x","reason":" "}""")]
    [InlineData("""{"op":"backupPath","root":"localAppData","path":"."}""")]
    [InlineData("""{"op":"backupPath","root":"windows","path":"x"}""")]
    [InlineData("""{"op":"backupPath","root":"localAppData","path":"x","restoreDeleted":"sim"}""")]
    [InlineData("""{"op":"backupPath","root":"localAppData","path":"x","restoreFrom":"C:/fora"}""")]
    public void Read_operacao_fora_da_lista_ou_perigosa_recusa(string operation) =>
        Assert.Throws<RecipeException>(() => TestRecipes.WithInstall($"[{operation}]"));

    [Fact]
    public void Divisao_da_tela_so_vale_ao_abrir_pela_steam()
    {
        var json = TestRecipes.Valid();
        json["launch"] = JsonNode.Parse("""{"kind":"steam","layout":{"file":"BepInEx/config/a.cfg","section":"s","key":"k","standard":"a","alternate":"b"}}""");
        Assert.Equal("b", TestRecipes.Read(json).Launch.Layout!.Alternate);
        json["launch"] = JsonNode.Parse("""{"kind":"modLauncher","path":"a.exe","layout":{"file":"BepInEx/config/a.cfg","section":"s","key":"k","standard":"a","alternate":"b"}}""");
        Assert.Throws<RecipeException>(() => TestRecipes.Read(json));
    }

    [Theory]
    [InlineData("""{"file":"BepInEx/plugins/mod.dll","section":"s","key":"k","standard":"a","alternate":"b"}""")]
    [InlineData("""{"file":"BepInEx/config/../../a.cfg","section":"s","key":"k","standard":"a","alternate":"b"}""")]
    [InlineData("""{"file":"BepInEx/config/pasta/a.cfg","section":"s","key":"k","standard":"a","alternate":"b"}""")]
    [InlineData("""{"file":"doorstop_config.ini","section":"s","key":"k","standard":"a","alternate":"b"}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg.exe","section":"s","key":"k","standard":"a","alternate":"b"}""")]
    [InlineData("""{"file":"C:/Windows/a.cfg","section":"s","key":"k","standard":"a","alternate":"b"}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg","section":"s","key":"k","standard":"a","alternate":"b\n[outra]"}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg","section":"s","key":"k","standard":"a\nk2 = 1","alternate":"b"}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg","section":"s","key":"k=x","standard":"a","alternate":"b"}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg","section":"s","key":"","standard":"a","alternate":"b"}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg","section":"s]","key":"k","standard":"a","alternate":"b"}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg","section":"s","key":"k","standard":"a"}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg","section":"s","key":"k","standard":"a","alternate":"b","extra":1}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg","section":"s","key":"k","standard":"a","alternate":"b\u2028[outra]"}""")]
    [InlineData("""{"file":"BepInEx/config/a.cfg","section":"s","key":"k","standard":"a\u2029k2 = 1","alternate":"b"}""")]
    public void Divisao_da_tela_nao_escreve_fora_da_configuracao_dos_mods(string layout)
    {
        var json = TestRecipes.Valid();
        json["launch"] = new JsonObject { ["kind"] = "steam", ["layout"] = JsonNode.Parse(layout) };
        Assert.Throws<RecipeException>(() => TestRecipes.Read(json));
    }

    [Theory]
    [InlineData("schemaVersion", "2")]
    [InlineData("id", "\"Tem Espaço\"")]
    [InlineData("game", """{"name":"x","steamAppId":0,"executable":"a.exe"}""")]
    [InlineData("game", """{"name":" ","steamAppId":1,"executable":"a.exe"}""")]
    [InlineData("game", """{"name":"x","steamAppId":1,"executable":"a.bat"}""")]
    [InlineData("players", """{"min":1,"max":4}""")]
    [InlineData("players", """{"min":3,"max":2}""")]
    [InlineData("testedGameBuilds", """["abc"]""")]
    [InlineData("status", "\"broken\"")]
    [InlineData("status", "\"verified\"")]
    [InlineData("status", "1")]
    [InlineData("launch", """{"kind":"modLauncher"}""")]
    [InlineData("launch", """{"kind":"modLauncher","path":"a.bat"}""")]
    [InlineData("launch", """{"kind":"steam","path":"a.exe"}""")]
    [InlineData("launch", """{"kind":"steam","args":"-x"}""")]
    [InlineData("packages", "[]")]
    [InlineData("prepare", """[{"op":"copy","from":"a","to":"b"}]""")]
    [InlineData("script", "\"calc\"")]
    [InlineData("packages", "null")]
    public void Read_campo_invalido_recusa(string field, string value)
    {
        var json = TestRecipes.Valid();
        json[field] = JsonNode.Parse(value);
        Assert.Throws<RecipeException>(() => TestRecipes.Read(json));
    }

    [Theory]
    [InlineData("id", "\"X\"")]
    [InlineData("author", "\"\"")]
    [InlineData("sha256", "\"PREENCHER_NA_CURADORIA\"")]
    [InlineData("sizeBytes", "0")]
    [InlineData("sizeBytes", "99999999999")]
    [InlineData("ref", "\"https://site.ruim/mod.zip\"")]
    [InlineData("ref", "\"Autor/Mod\"")]
    [InlineData("ref", "\"Autor/../1.0\"")]
    [InlineData("ref", "\"Autor/Mod/1.0?x=1\"")]
    [InlineData("source", "\"http\"")]
    [InlineData("install", "[]")]
    public void Read_pacote_invalido_recusa(string field, string value)
    {
        var json = TestRecipes.Valid();
        json["packages"]![0]![field] = JsonNode.Parse(value);
        Assert.Throws<RecipeException>(() => TestRecipes.Read(json));
    }

    [Fact]
    public void Read_pacotes_com_mesmo_id_recusa()
    {
        var json = TestRecipes.Valid();
        json["packages"]!.AsArray().Add(json["packages"]![0]!.DeepClone());
        Assert.Throws<RecipeException>(() => TestRecipes.Read(json));
    }

    [Fact]
    public void Read_json_quebrado_grande_duplicado_ou_nulo_recusa()
    {
        Assert.Throws<RecipeException>(() => RecipeReader.Read("{"u8));
        Assert.Throws<RecipeException>(() => RecipeReader.Read("null"u8));
        Assert.Throws<RecipeException>(() => RecipeReader.Read(new byte[RecipeReader.MaxBytes + 1]));
        var text = TestRecipes.Valid().ToJsonString().Replace("\"schemaVersion\":1", "\"schemaVersion\":1,\"schemaVersion\":1", StringComparison.Ordinal);
        Assert.Throws<RecipeException>(() => RecipeReader.Read(Encoding.UTF8.GetBytes(text)));
    }

    [Fact]
    public void Read_verified_e_broken_completos_aceita()
    {
        var json = TestRecipes.Valid();
        json["status"] = "verified";
        json["verifiedOn"] = "2026-12-28";
        json["testedGameBuilds"] = new JsonArray("123");
        Assert.Equal(new DateOnly(2026, 12, 28), TestRecipes.Read(json).VerifiedOn);

        json["status"] = "broken";
        json["statusReason"] = "o jogo mudou";
        json["packages"] = new JsonArray();
        Assert.Equal("o jogo mudou", TestRecipes.Read(json).StatusReason);
    }

    [Theory]
    [InlineData(PackageSource.Thunderstore, "A/B/1.0", "https://thunderstore.io/package/download/A/B/1.0/")]
    [InlineData(PackageSource.GitHub, "A/B/v1/x.zip", "https://github.com/A/B/releases/download/v1/x.zip")]
    [InlineData(PackageSource.GitHub, "A/B/v1/x-1.0+gab.zip", "https://github.com/A/B/releases/download/v1/x-1.0%2Bgab.zip")]
    [InlineData(PackageSource.GitHub, "A/B/archive/0123456789abcdef0123456789abcdef01234567.zip", "https://github.com/A/B/archive/0123456789abcdef0123456789abcdef01234567.zip")]
    [InlineData(PackageSource.Nexus, "eldenring/510/99", null)]
    [InlineData(PackageSource.Nexus, "darksouls3/1895", null)]
    public void PackageReference_monta_o_endereco(PackageSource source, string value, string? expected)
    {
        Assert.True(PackageReference.TryParse(source, value, out var reference));
        Assert.Equal(expected, reference.DownloadUri?.AbsoluteUri);
        Assert.Equal(Uri.UriSchemeHttps, reference.PageUri.Scheme);
    }

    [Theory]
    [InlineData(PackageSource.Nexus, "eldenring/abc/99")]
    [InlineData(PackageSource.Nexus, "eldenring/abc")]
    [InlineData(PackageSource.GitHub, "A/B/v1")]
    [InlineData(PackageSource.GitHub, "A/B/v1/x%2F..%2Fy.zip")]
    public void PackageReference_formato_errado_recusa(PackageSource source, string value) =>
        Assert.False(PackageReference.TryParse(source, value, out _));
}
