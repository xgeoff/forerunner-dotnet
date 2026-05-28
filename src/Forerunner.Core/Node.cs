namespace Forerunner.Core;

public static class Node
{
    public static INode<TContext> From<TContext>(Func<TContext, NodeOutcome<TContext>> execute) =>
        new DelegateNode<TContext>(execute);

    private sealed class DelegateNode<TContext>(Func<TContext, NodeOutcome<TContext>> execute) : INode<TContext>
    {
        public NodeOutcome<TContext> Execute(TContext context) => execute(context);
    }
}
