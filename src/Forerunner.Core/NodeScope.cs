namespace Forerunner.Core;

public sealed class NodeScope<TContext>(TContext context)
{
    private NodeOutcome<TContext>? _outcome;

    public void Stop(Func<TContext, TContext> transform) =>
        _outcome = NodeOutcome<TContext>.Stop(transform(context));

    public void Next(string nodeId, Func<TContext, TContext> transform) =>
        _outcome = NodeOutcome<TContext>.Next(transform(context), nodeId);

    public void ContinueWith(Func<TContext, TContext> transform) =>
        _outcome = NodeOutcome<TContext>.ContinueWith(transform(context));

    public void Fatal(Exception error) =>
        _outcome = NodeOutcome<TContext>.Fatal(context, error);

    internal NodeOutcome<TContext> Build() =>
        _outcome ?? throw new InvalidOperationException("Node must define an outcome");
}
