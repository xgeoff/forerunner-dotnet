namespace Forerunner.Toml;

public sealed record TomlNodeDefinition(
    string Id,
    string? Label = null,
    string? Handler = null,
    string Type = "task");
