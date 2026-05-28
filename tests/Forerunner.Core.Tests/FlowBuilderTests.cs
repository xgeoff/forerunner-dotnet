using Forerunner.Core;

namespace Forerunner.Core.Tests;

public sealed class FlowBuilderTests
{
    [Fact]
    public void LinearFlowWorks()
    {
        var flow = FlowBuilder<IntContext>
            .Start("addTen")
            .Node("addTen", ctx =>
                NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 10 }))
            .Then("multiplyByTwo", ctx =>
                NodeOutcome<IntContext>.Stop(ctx with { Value = ctx.Value * 2 }))
            .Build();

        var completed = Assert.IsType<ExecutionResult<IntContext>.CompletedResult>(
            new WorkflowEngine().Execute(flow, new IntContext(5)));

        Assert.Equal(30, completed.Context.Value);
    }

    [Fact]
    public void DuplicateEdgeFails()
    {
        Assert.Throws<InvalidOperationException>(() =>
            FlowBuilder<IntContext>
                .Start("a")
                .Node("a", ctx => NodeOutcome<IntContext>.ContinueWith(ctx))
                .Then("b")
                .Then("c"));
    }

    [Fact]
    public void MissingStartFails()
    {
        Assert.Throws<InvalidOperationException>(() =>
            FlowBuilder<IntContext>
                .Start("missing")
                .Node("a", ctx => NodeOutcome<IntContext>.Stop(ctx))
                .Build());
    }

    [Fact]
    public void MissingTargetFails()
    {
        Assert.Throws<InvalidOperationException>(() =>
            FlowBuilder<IntContext>
                .Start("a")
                .Node("a", ctx => NodeOutcome<IntContext>.ContinueWith(ctx))
                .Then("missing")
                .Build());
    }

    [Fact]
    public void NodeScopeDslWorks()
    {
        var flow = FlowBuilder<IntContext>
            .Start("addTen")
            .Node("addTen", scope =>
            {
                scope.ContinueWith(ctx => ctx with { Value = ctx.Value + 10 });
            })
            .Then("multiplyByTwo", scope =>
            {
                scope.Stop(ctx => ctx with { Value = ctx.Value * 2 });
            })
            .Build();

        var completed = Assert.IsType<ExecutionResult<IntContext>.CompletedResult>(
            new WorkflowEngine().Execute(flow, new IntContext(5)));

        Assert.Equal(30, completed.Context.Value);
    }
}
