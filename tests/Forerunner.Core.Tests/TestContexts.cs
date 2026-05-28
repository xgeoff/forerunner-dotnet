namespace Forerunner.Core.Tests;

public sealed record IntContext(int Value);

public sealed record PathContext(IReadOnlyList<string>? Visited = null)
{
    public IReadOnlyList<string> Visited { get; init; } = Visited ?? [];

    public PathContext Add(string value) =>
        this with { Visited = Visited.Concat([value]).ToArray() };
}
