namespace Forerunner.Core;

public sealed class WorkflowEngine(EngineConfig? config = null)
{
    private readonly EngineConfig _config = config ?? new EngineConfig();

    public ExecutionResult<TContext> Execute<TContext>(
        Workflow<TContext> workflow,
        TContext initialContext)
    {
        var currentContext = initialContext;
        var currentNodeId = workflow.StartNode;
        var violations = new List<Violation>();
        var hasError = false;
        var steps = 0;

        while (true)
        {
            if (steps++ > _config.MaxSteps)
            {
                return new ExecutionResult<TContext>.FatalResult(
                    currentContext,
                    new InvalidOperationException("Max steps exceeded"),
                    violations.ToArray());
            }

            if (!workflow.Nodes.TryGetValue(currentNodeId, out var node))
            {
                return new ExecutionResult<TContext>.FatalResult(
                    currentContext,
                    new InvalidOperationException($"Node not found: {currentNodeId}"),
                    violations.ToArray());
            }

            NodeOutcome<TContext> outcome;
            try
            {
                outcome = node.Execute(currentContext);
            }
            catch (Exception ex)
            {
                return new ExecutionResult<TContext>.FatalResult(
                    currentContext,
                    ex,
                    violations.ToArray());
            }

            switch (outcome)
            {
                case NodeOutcome<TContext>.FatalOutcome fatal:
                    return new ExecutionResult<TContext>.FatalResult(
                        fatal.Context,
                        fatal.Error,
                        violations.ToArray());

                case NodeOutcome<TContext>.StopOutcome stop:
                    AddViolations(stop.Violations, violations, ref hasError);
                    return new ExecutionResult<TContext>.CompletedResult(
                        stop.Context,
                        violations.ToArray());

                case NodeOutcome<TContext>.ContinueOutcome cont:
                    AddViolations(cont.Violations, violations, ref hasError);
                    if (_config.FailFastOnError && hasError)
                    {
                        return new ExecutionResult<TContext>.ValidationFailedResult(
                            cont.Context,
                            violations.ToArray());
                    }

                    currentContext = cont.Context;
                    if (!workflow.ContinueTo.TryGetValue(currentNodeId, out var defaultNext))
                    {
                        return new ExecutionResult<TContext>.CompletedResult(
                            currentContext,
                            violations.ToArray());
                    }

                    currentNodeId = defaultNext;
                    break;

                case NodeOutcome<TContext>.NextOutcome next:
                    AddViolations(next.Violations, violations, ref hasError);
                    if (_config.FailFastOnError && hasError)
                    {
                        return new ExecutionResult<TContext>.ValidationFailedResult(
                            next.Context,
                            violations.ToArray());
                    }

                    currentContext = next.Context;
                    currentNodeId = next.NextNodeId;
                    break;

                default:
                    return new ExecutionResult<TContext>.FatalResult(
                        currentContext,
                        new InvalidOperationException($"Unknown node outcome: {outcome.GetType().Name}"),
                        violations.ToArray());
            }
        }
    }

    private static void AddViolations(
        IReadOnlyList<Violation> newViolations,
        List<Violation> violations,
        ref bool hasError)
    {
        if (newViolations.Count == 0)
        {
            return;
        }

        violations.AddRange(newViolations);
        if (!hasError)
        {
            hasError = newViolations.Any(v => v.Severity == Severity.Error);
        }
    }
}
