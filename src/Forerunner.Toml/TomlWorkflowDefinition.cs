namespace Forerunner.Toml;

public sealed record TomlWorkflowDefinition(
    string Workflow,
    string StartNode,
    IReadOnlyDictionary<string, TomlNodeDefinition> Nodes,
    IReadOnlyDictionary<string, string> Continue,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, TomlRouteDefinition>> Routes);
