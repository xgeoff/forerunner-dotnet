using Forerunner.Core;

namespace Forerunner.Core.Tests;

public sealed class WorkflowEngineTests
{
    [Fact]
    public void ContinueRoutingCompletesThroughDefaultPath()
    {
        var workflow = new Workflow<IntContext>(
            "addTen",
            new Dictionary<string, INode<IntContext>>
            {
                ["addTen"] = Node.From<IntContext>(ctx =>
                    NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 10 })),
                ["multiplyByTwo"] = Node.From<IntContext>(ctx =>
                    NodeOutcome<IntContext>.Stop(ctx with { Value = ctx.Value * 2 }))
            },
            new Dictionary<string, string>
            {
                ["addTen"] = "multiplyByTwo"
            });

        var result = new WorkflowEngine().Execute(workflow, new IntContext(5));
        var completed = Assert.IsType<ExecutionResult<IntContext>.CompletedResult>(result);
        Assert.Equal(30, completed.Context.Value);
    }

    [Fact]
    public void NextRoutingOverridesDefaultPath()
    {
        var workflow = new Workflow<PathContext>(
            "start",
            new Dictionary<string, INode<PathContext>>
            {
                ["start"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.Next(ctx.Add("start"), "branch")),
                ["fallback"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.Stop(ctx.Add("fallback"))),
                ["branch"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.Stop(ctx.Add("branch")))
            },
            new Dictionary<string, string>
            {
                ["start"] = "fallback"
            });

        var completed = Assert.IsType<ExecutionResult<PathContext>.CompletedResult>(
            new WorkflowEngine().Execute(workflow, new PathContext()));

        Assert.Equal(["start", "branch"], completed.Context.Visited);
    }

    [Fact]
    public void ViolationsAccumulate()
    {
        var workflow = new Workflow<PathContext>(
            "first",
            new Dictionary<string, INode<PathContext>>
            {
                ["first"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.ContinueWith(
                        ctx.Add("first"),
                        [Violation.Warning("WARN_1", "warning")])),
                ["second"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.Stop(
                        ctx.Add("second"),
                        [Violation.Error("ERR_1", "error")]))
            },
            new Dictionary<string, string> { ["first"] = "second" });

        var completed = Assert.IsType<ExecutionResult<PathContext>.CompletedResult>(
            new WorkflowEngine().Execute(workflow, new PathContext()));

        Assert.Equal(["WARN_1", "ERR_1"], completed.Violations.Select(v => v.Code));
    }

    [Fact]
    public void FailFastStopsOnError()
    {
        var workflow = new Workflow<PathContext>(
            "first",
            new Dictionary<string, INode<PathContext>>
            {
                ["first"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.ContinueWith(
                        ctx.Add("first"),
                        [Violation.Error("ERR_1", "error")])),
                ["second"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.Stop(ctx.Add("second")))
            },
            new Dictionary<string, string> { ["first"] = "second" });

        var failed = Assert.IsType<ExecutionResult<PathContext>.ValidationFailedResult>(
            new WorkflowEngine(new EngineConfig(FailFastOnError: true)).Execute(workflow, new PathContext()));

        Assert.Equal(["first"], failed.Context.Visited);
        Assert.Equal(["ERR_1"], failed.Violations.Select(v => v.Code));
    }

    [Fact]
    public void WarningDoesNotTriggerFailFast()
    {
        var workflow = new Workflow<PathContext>(
            "first",
            new Dictionary<string, INode<PathContext>>
            {
                ["first"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.ContinueWith(
                        ctx.Add("first"),
                        [Violation.Warning("WARN_1", "warning")])),
                ["second"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.Stop(ctx.Add("second")))
            },
            new Dictionary<string, string> { ["first"] = "second" });

        var completed = Assert.IsType<ExecutionResult<PathContext>.CompletedResult>(
            new WorkflowEngine(new EngineConfig(FailFastOnError: true)).Execute(workflow, new PathContext()));

        Assert.Equal(["first", "second"], completed.Context.Visited);
    }

    [Fact]
    public void MissingNodeReturnsFatal()
    {
        var workflow = new Workflow<IntContext>(
            "missing",
            new Dictionary<string, INode<IntContext>>());

        var fatal = Assert.IsType<ExecutionResult<IntContext>.FatalResult>(
            new WorkflowEngine().Execute(workflow, new IntContext(1)));

        Assert.Contains("Node not found: missing", fatal.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MaxStepsReturnsFatal()
    {
        var workflow = new Workflow<IntContext>(
            "loop",
            new Dictionary<string, INode<IntContext>>
            {
                ["loop"] = Node.From<IntContext>(ctx =>
                    NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 1 }))
            },
            new Dictionary<string, string> { ["loop"] = "loop" });

        var fatal = Assert.IsType<ExecutionResult<IntContext>.FatalResult>(
            new WorkflowEngine(new EngineConfig(MaxSteps: 5)).Execute(workflow, new IntContext(0)));

        Assert.Contains("Max steps exceeded", fatal.Error.Message, StringComparison.Ordinal);
    }
}
