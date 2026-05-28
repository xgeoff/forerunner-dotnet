using Forerunner.Core;
using Forerunner.Toml;

namespace Forerunner.Core.Tests;

public sealed class TomlWorkflowLoaderTests
{
    [Fact]
    public void WorkflowLoadsAndExecutes()
    {
        const string text = """
workflow = "linear"
start = "addTen"

[nodes.addTen]
label = "Add Ten"
handler = "addTen"

[nodes.multiplyByTwo]
label = "Multiply By Two"
handler = "multiplyByTwo"

[continue]
addTen = "multiplyByTwo"
""";

        var workflow = TomlWorkflowLoader.Load(
            text,
            new Dictionary<string, INode<IntContext>>
            {
                ["addTen"] = Node.From<IntContext>(ctx =>
                    NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 10 })),
                ["multiplyByTwo"] = Node.From<IntContext>(ctx =>
                    NodeOutcome<IntContext>.Stop(ctx with { Value = ctx.Value * 2 }))
            });

        var completed = Assert.IsType<ExecutionResult<IntContext>.CompletedResult>(
            new WorkflowEngine().Execute(workflow, new IntContext(5)));

        Assert.Equal(30, completed.Context.Value);
    }

    [Fact]
    public void RouteTargetsAreValidated()
    {
        const string text = """
workflow = "invalid"
start = "start"

[nodes.start]
handler = "start"

[routes.start.approve]
to = "missing"
""";

        Assert.Throws<TomlWorkflowException>(() =>
            TomlWorkflowLoader.Parse(text));
    }

    [Fact]
    public void EndNodesCanOmitHandlers()
    {
        const string text = """
workflow = "end-node"
start = "start"

[nodes.start]
handler = "start"

[nodes.done]
type = "end"

[continue]
start = "done"
""";

        var workflow = TomlWorkflowLoader.Load(
            text,
            new Dictionary<string, INode<PathContext>>
            {
                ["start"] = Node.From<PathContext>(ctx =>
                    NodeOutcome<PathContext>.ContinueWith(ctx.Add("start")))
            });

        var completed = Assert.IsType<ExecutionResult<PathContext>.CompletedResult>(
            new WorkflowEngine().Execute(workflow, new PathContext()));

        Assert.Equal(["start"], completed.Context.Visited);
    }
}
