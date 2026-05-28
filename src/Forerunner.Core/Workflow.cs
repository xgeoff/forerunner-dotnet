namespace Forerunner.Core;

public sealed record Workflow<TContext>(
    string StartNode,
    IReadOnlyDictionary<string, INode<TContext>> Nodes,
    IReadOnlyDictionary<string, string> ContinueTo)
{
    public Workflow(
        string startNode,
        IReadOnlyDictionary<string, INode<TContext>> nodes)
        : this(startNode, nodes, new Dictionary<string, string>())
    {
    }
}
