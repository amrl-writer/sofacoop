namespace SofaCoop.Core.Recipes;

public sealed class RecipeException : Exception
{
    public RecipeException(IReadOnlyList<string> problems)
        : base("Receita inválida: " + string.Join("; ", problems)) => Problems = problems;

    public RecipeException(string problem, Exception inner)
        : base("Receita inválida: " + problem, inner) => Problems = [problem];

    public IReadOnlyList<string> Problems { get; }
}
