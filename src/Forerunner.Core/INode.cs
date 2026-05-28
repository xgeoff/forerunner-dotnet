namespace Forerunner.Core;

public interface INode<TContext>
{
    NodeOutcome<TContext> Execute(TContext context);
}
