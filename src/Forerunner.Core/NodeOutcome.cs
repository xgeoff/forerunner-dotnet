namespace Forerunner.Core;

public abstract record NodeOutcome<TContext>
{
    public sealed record ContinueOutcome(
        TContext Context,
        IReadOnlyList<Violation> Violations) : NodeOutcome<TContext>;

    public sealed record NextOutcome(
        TContext Context,
        string NextNodeId,
        IReadOnlyList<Violation> Violations) : NodeOutcome<TContext>;

    public sealed record StopOutcome(
        TContext Context,
        IReadOnlyList<Violation> Violations) : NodeOutcome<TContext>;

    public sealed record FatalOutcome(
        TContext Context,
        Exception Error) : NodeOutcome<TContext>;

    public static NodeOutcome<TContext> ContinueWith(TContext context) =>
        new ContinueOutcome(context, Array.Empty<Violation>());

    public static NodeOutcome<TContext> ContinueWith(
        TContext context,
        IReadOnlyList<Violation> violations) =>
        new ContinueOutcome(context, violations);

    public static NodeOutcome<TContext> Next(TContext context, string nextNodeId) =>
        new NextOutcome(context, nextNodeId, Array.Empty<Violation>());

    public static NodeOutcome<TContext> Next(
        TContext context,
        string nextNodeId,
        IReadOnlyList<Violation> violations) =>
        new NextOutcome(context, nextNodeId, violations);

    public static NodeOutcome<TContext> Stop(TContext context) =>
        new StopOutcome(context, Array.Empty<Violation>());

    public static NodeOutcome<TContext> Stop(
        TContext context,
        IReadOnlyList<Violation> violations) =>
        new StopOutcome(context, violations);

    public static NodeOutcome<TContext> Fatal(TContext context, Exception error) =>
        new FatalOutcome(context, error);
}
