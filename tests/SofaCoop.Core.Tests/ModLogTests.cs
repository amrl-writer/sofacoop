using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Tests;

public class ModLogTests
{
    private const string Healthy = "[Message:   BepInEx] Chainloader startup complete";

    /// <summary>As três primeiras são de registros de verdade.</summary>
    [Theory]
    [InlineData("[Error  : Unity Log] TypeLoadException: Could not resolve type with token 0100002b from typeref (expected class 'MainMenu' in assembly 'Assembly-CSharp')")]
    [InlineData("[Error  : Unity Log] [SplitScreen] could not hook the game: System.ArgumentNullException")]
    [InlineData("[20:51:41.686] [ERROR] Failed to load Melon 'EightXbox.EightXboxMod': Failed to create an instance of the Melon.")]
    [InlineData("[Error  :   BepInEx] Could not load [Mod 1.0.0] because it has missing dependencies: outro")]
    [InlineData("[ERROR] System.MissingMethodException: Method not found")]
    public void Reconhece_mod_que_nao_combina(string line) => Assert.Equal(ModHealth.Broken, ModLog.Check([Healthy, line]));

    [Theory]
    [InlineData("[Warning: Unity Log] [SplitScreen] hiker icons not found on the sign")]
    [InlineData("[Error  : Unity Log] ReflectionTypeLoadException: Exception of type 'System.Reflection.ReflectionTypeLoadException' was thrown.")]
    [InlineData("[Error  : Unity Log] NullReferenceException: do próprio jogo")]
    public void Nao_culpa_o_mod_por_erro_do_jogo(string line) => Assert.Equal(ModHealth.Loaded, ModLog.Check([Healthy, line]));

    [Theory]
    [InlineData("native-splitscreen", ScreenKind.Split)]
    [InlineData("shared-screen", ScreenKind.Together)]
    [InlineData("dual-instance", ScreenKind.Windows)]
    public void Tipo_de_tela_vem_do_modo_do_mod(string mode, ScreenKind expected)
    {
        var json = TestRecipes.Valid();
        json["mode"] = mode;
        Assert.Equal(expected, TestRecipes.Read(json).PlayersSee);
    }

    [Fact]
    public void Programa_avulso_tem_que_dizer_o_tipo_de_tela_e_mod_nao_pode()
    {
        var program = TestRecipes.Standalone();
        Assert.Equal(ScreenKind.Together, TestRecipes.Read(program).PlayersSee);
        program.Remove("screen");
        Assert.Throws<RecipeException>(() => TestRecipes.Read(program));
        var mod = TestRecipes.Valid();
        mod["screen"] = "split";
        Assert.Throws<RecipeException>(() => TestRecipes.Read(mod));
    }
}
