using SofaCoop.Core.Packages;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Planning;

public static class InstallPlanner
{
    private const long MaxConfigBytes = 4 * 1024 * 1024;

    // Trocar estes arquivos é como emuladores de Steam funcionam. No jogo da pessoa, nunca. Só nas pastas que o próprio
    // launcher monta, uma por jogador, e apaga inteiras (ADR 0019).
    private static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "steam_api.dll", "steam_api64.dll", "steamclient.dll", "steamclient64.dll",
    };

    /// <summary>Verificações que dá para fazer antes de baixar qualquer coisa.</summary>
    public static IReadOnlyList<PlanProblem> CheckGame(Recipe recipe, IGameFiles game)
    {
        var problems = new List<PlanProblem>();
        if (recipe.Mode != CoopMode.Standalone && !game.FileExists(recipe.Game.Executable))
            problems.Add(new(PlanProblemKind.MissingRequiredFile, recipe.Game.Executable));

        foreach (var operation in recipe.Prepare.Concat(recipe.Packages.SelectMany(p => p.Install)))
        {
            switch (operation)
            {
                case RequireFileOperation r when !game.FileExists(r.Path):
                    problems.Add(new(PlanProblemKind.MissingRequiredFile, r.Path));
                    break;
                case ConflictFileOperation c when game.FileExists(c.Path) || game.DirectoryExists(c.Path):
                    problems.Add(new(PlanProblemKind.ConflictingFile, c.Path, c.Reason));
                    break;
            }
        }

        return problems;
    }

    public static InstallPlan Create(Recipe recipe, IReadOnlyDictionary<string, IPackageContents> packages, IGameFiles game)
    {
        var problems = CheckGame(recipe, game).ToList();
        var targets = new Targets(game, recipe.Mode == CoopMode.Standalone ? null : recipe.Game.Executable, recipe.Launch.Copies is not null, problems);
        foreach (var package in recipe.Packages)
        {
            var contents = packages[package.Id];
            foreach (var operation in package.Install) Apply(operation, package.Id, contents, targets, problems);
        }

        targets.CheckFileUsedAsFolder();
        if (problems.Count > 0) throw new PlanException(problems);

        var backups = recipe.Prepare.Concat(recipe.Packages.SelectMany(p => p.Install)).OfType<BackupPathOperation>().Distinct().ToList();
        return new InstallPlan(recipe, targets.Files, backups, targets.TotalBytes);
    }

    private static void Apply(RecipeOperation operation, string packageId, IPackageContents contents, Targets targets, List<PlanProblem> problems)
    {
        switch (operation)
        {
            case ExtractOperation e:
                var prefix = e.From == SafeRelativePath.Root ? string.Empty : e.From.Value + "/";
                var inside = contents.Entries.Where(x => x.Path.Value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
                if (inside.Count == 0) problems.Add(new(PlanProblemKind.MissingPackageFile, e.From, packageId));
                foreach (var entry in inside)
                    targets.AddFromPackage(e.To.Append(entry.Path.Value[prefix.Length..]), packageId, entry);
                break;

            case CopyOperation c:
                if (contents.Entries.FirstOrDefault(x => x.Path == c.From) is { } file) targets.AddFromPackage(c.To, packageId, file);
                else problems.Add(new(PlanProblemKind.MissingPackageFile, c.From, packageId));
                break;

            case WriteIniOperation i:
                targets.Edit(i.File, contents, packageId, text => ConfigEditor.SetIni(text, i.Section, i.Key, i.Value));
                break;

            case WriteJsonOperation j:
                targets.Edit(j.File, contents, packageId, text => ConfigEditor.SetJson(text, j.Path, j.Value));
                break;
        }
    }

    private sealed class Targets(IGameFiles game, SafeRelativePath? protectedExecutable, bool ownFolder, List<PlanProblem> problems)
    {
        private readonly Dictionary<SafeRelativePath, (FileOrigin Origin, long Length)> _files = [];
        private readonly List<SafeRelativePath> _order = [];

        public long TotalBytes => _files.Values.Sum(f => f.Length);

        public IReadOnlyList<PlannedFile> Files =>
            _order.Select(p => new PlannedFile(p, _files[p].Origin, game.FileExists(p))).ToList();

        public void AddFromPackage(SafeRelativePath path, string packageId, PackageEntry entry)
        {
            if (_files.ContainsKey(path)) problems.Add(new(PlanProblemKind.DuplicateTarget, path, packageId));
            else Set(path, new PackageFileOrigin(packageId, entry.Path), entry.Length);
        }

        public void Edit(SafeRelativePath path, IPackageContents contents, string packageId, Func<string, string> edit)
        {
            try
            {
                var current = ReadCurrent(path, contents, packageId);
                var updated = ConfigEditor.Encode(edit(ConfigEditor.Decode(current)), current);
                Set(path, new GeneratedOrigin(updated), updated.Length);
            }
            catch (FormatException ex)
            {
                problems.Add(new(PlanProblemKind.UnreadableConfig, path, ex.Message));
            }
        }

        public void CheckFileUsedAsFolder()
        {
            foreach (var path in _order)
            {
                for (var i = path.Value.IndexOf('/', StringComparison.Ordinal); i >= 0; i = path.Value.IndexOf('/', i + 1))
                {
                    var parent = SafeRelativePath.Parse(path.Value[..i]);
                    if (!_files.ContainsKey(parent) && !game.FileExists(parent)) continue;
                    problems.Add(new(PlanProblemKind.PathTypeMismatch, parent));
                    break;
                }
            }
        }

        private void Set(SafeRelativePath path, FileOrigin origin, long length)
        {
            if (path == protectedExecutable || (!ownFolder && ProtectedNames.Contains(path.Value.Split('/')[^1])))
            {
                problems.Add(new(PlanProblemKind.ProtectedTarget, path));
                return;
            }

            if (game.DirectoryExists(path))
            {
                problems.Add(new(PlanProblemKind.PathTypeMismatch, path));
                return;
            }

            if (_files.TryAdd(path, (origin, length))) _order.Add(path);
            else _files[path] = (origin, length);
        }

        private byte[] ReadCurrent(SafeRelativePath path, IPackageContents contents, string packageId)
        {
            if (_files.TryGetValue(path, out var planned))
            {
                if (planned.Origin is GeneratedOrigin g) return g.Content.ToArray();
                if (planned.Origin is PackageFileOrigin p && p.PackageId == packageId)
                {
                    if (planned.Length > MaxConfigBytes) throw new FormatException("arquivo grande demais");
                    using var stream = contents.Open(p.EntryPath);
                    using var copy = new MemoryStream();
                    stream.CopyTo(copy);
                    return copy.ToArray();
                }

                throw new FormatException("arquivo pertence a outro pacote");
            }

            return game.FileExists(path) ? game.ReadAllBytes(path) : [];
        }
    }
}
