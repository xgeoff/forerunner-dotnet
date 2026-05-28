namespace Forerunner.Core;

public sealed class FlowBuilder<TContext>
{
    private readonly string _startNode;
    private readonly Dictionary<string, INode<TContext>> _nodes = new();
    private readonly Dictionary<string, string> _continueTo = new();
    private string? _lastDefinedNodeId;

    private FlowBuilder(string startNode)
    {
        _startNode = startNode;
    }

    public static FlowBuilder<TContext> Start(string startNode) =>
        new(startNode);

    public FlowBuilder<TContext> Node(
        string id,
        Func<TContext, NodeOutcome<TContext>> block)
    {
        if (_nodes.ContainsKey(id))
        {
            throw new InvalidOperationException($"Duplicate node id: {id}");
        }

        _nodes[id] = Forerunner.Core.Node.From(block);
        _lastDefinedNodeId = id;
        return this;
    }

    public FlowBuilder<TContext> Node(
        string id,
        Action<NodeScope<TContext>> block)
    {
        return Node(id, context =>
        {
            var scope = new NodeScope<TContext>(context);
            block(scope);
            return scope.Build();
        });
    }

    public FlowBuilder<TContext> Then(string nextId)
    {
        var from = _lastDefinedNodeId
            ?? throw new InvalidOperationException("No previously defined node to connect from");

        if (_continueTo.ContainsKey(from))
        {
            throw new InvalidOperationException($"Default edge already defined from node: {from}");
        }

        _continueTo[from] = nextId;
        return this;
    }

    public FlowBuilder<TContext> Then(
        string nodeId,
        Func<TContext, NodeOutcome<TContext>> block)
    {
        Then(nodeId);
        Node(nodeId, block);
        return this;
    }

    public FlowBuilder<TContext> Then(
        string nodeId,
        Action<NodeScope<TContext>> block)
    {
        Then(nodeId);
        Node(nodeId, block);
        return this;
    }

    public Workflow<TContext> Build()
    {
        if (!_nodes.ContainsKey(_startNode))
        {
            throw new InvalidOperationException($"Start node not found: {_startNode}");
        }

        var missingTargets = _continueTo.Values
            .Where(target => !_nodes.ContainsKey(target))
            .Distinct()
            .ToArray();

        if (missingTargets.Length > 0)
        {
            throw new InvalidOperationException(
                $"Edge target node(s) not found: {string.Join(", ", missingTargets)}");
        }

        return new Workflow<TContext>(
            _startNode,
            new Dictionary<string, INode<TContext>>(_nodes),
            new Dictionary<string, string>(_continueTo));
    }
}
