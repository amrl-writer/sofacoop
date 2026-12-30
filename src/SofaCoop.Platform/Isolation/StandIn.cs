using System.Reflection.PortableExecutable;
using System.Text;

namespace SofaCoop.Platform.Isolation;

/// <summary>
/// A DLL de isolamento, com o nome de uma DLL do Windows que o jogo já carrega ao abrir. Assim ela entra antes da
/// primeira linha do jogo, e nada mexe na memória dele por fora. Sem a configuração do SofaCoop, ela só repassa
/// tudo à DLL verdadeira.
/// </summary>
internal static class StandIn
{
    private const string Prefix = "isolamento/";
    private const string Partial = ".sofacoop-parcial";

    /// <summary>Na ordem de escolha. version.dll e winmm.dll serviriam em mais jogos, mas o Defender as acusa (ADR 0018).</summary>
    private static readonly string[] Names = ["xinput1_3.dll", "xinput1_4.dll", "xinput9_1_0.dll", "dinput8.dll"];

    /// <summary>Todas trazem isto nas propriedades do arquivo. As do próprio Couchlink, não.</summary>
    private static readonly byte[] Mark = Encoding.Unicode.GetBytes("SofaCoop");

    /// <summary>Falso num programa compilado sem baixar as DLLs do CI.</summary>
    public static bool Available => typeof(StandIn).Assembly.GetManifestResourceInfo(Prefix + Names[0]) is not null;

    /// <returns>Onde a DLL ficou, ou nulo quando nenhuma serve neste jogo.</returns>
    public static string? Install(string executable)
    {
        if (!Available) return null;
        var folder = Path.GetDirectoryName(executable)!;
        var loaded = LoadedAtStart(executable);
        foreach (var name in Names)
        {
            var path = Path.Combine(folder, name);
            // Um mod pode já usar esse nome. O arquivo dele fica como está.
            if (!loaded.Contains(name) || (File.Exists(path) && !IsOurs(path))) continue;
            Write(name, path);
            return path;
        }

        return null;
    }

    /// <summary>Tira as que sobraram, por exemplo depois de uma queda de energia.</summary>
    public static void RemoveFrom(string folder)
    {
        foreach (var path in Names.Select(n => Path.Combine(folder, n)))
        {
            File.Delete(path + Partial);
            if (File.Exists(path) && IsOurs(path)) File.Delete(path);
        }
    }

    /// <summary>Com outro nome até estar inteira: pela metade, ela impediria o jogo de abrir e ninguém saberia que é nossa.</summary>
    private static void Write(string name, string path)
    {
        var partial = path + Partial;
        try
        {
            File.Delete(partial);
            using (var source = typeof(StandIn).Assembly.GetManifestResourceStream(Prefix + name)!)
            using (var target = new FileStream(partial, FileMode.CreateNew, FileAccess.Write))
                source.CopyTo(target);
            File.Move(partial, path, overwrite: true);
        }
        finally
        {
            File.Delete(partial);
        }
    }

    private static bool IsOurs(string path) => new FileInfo(path).Length < 8 * 1024 * 1024 && File.ReadAllBytes(path).AsSpan().IndexOf(Mark) >= 0;

    /// <summary>O que o Windows carrega antes de o jogo começar: o que o programa pede e o que as DLLs dele, na mesma pasta, pedem.</summary>
    private static HashSet<string> LoadedAtStart(string executable)
    {
        var folder = Path.GetDirectoryName(executable)!;
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Queue<string>([executable]);
        while (pending.TryDequeue(out var path))
            foreach (var name in Imports(path))
                if (found.Add(name) && !Names.Contains(name, StringComparer.OrdinalIgnoreCase) && name == Path.GetFileName(name) && File.Exists(Path.Combine(folder, name)))
                    pending.Enqueue(Path.Combine(folder, name));
        return found;
    }

    internal static IReadOnlyList<string> Imports(string path)
    {
        try
        {
            using var file = new PEReader(File.OpenRead(path));
            // As DLLs são de 64 bits, e um programa de 32 não abriria com elas.
            if (file.PEHeaders is not { PEHeader: { } header, CoffHeader.Machine: Machine.Amd64 } || header.ImportTableDirectory.Size == 0) return [];
            var names = new List<string>();
            var table = file.GetSectionData(header.ImportTableDirectory.RelativeVirtualAddress).GetReader();
            while (table.RemainingBytes >= 20)
            {
                table.Offset += 12;
                var name = table.ReadInt32();
                table.Offset += 4;
                if (name == 0) break;
                var text = file.GetSectionData(name).GetReader();
                var end = text.IndexOf(0);
                if (end is > 0 and < 260) names.Add(Encoding.ASCII.GetString(text.ReadBytes(end)));
            }

            return names;
        }
        catch (BadImageFormatException)
        {
            return [];
        }
    }
}
