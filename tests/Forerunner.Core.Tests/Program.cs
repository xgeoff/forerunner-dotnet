using Forerunner.Core;
using Forerunner.Toml;

var tests = new (string Name, Action Test)[]
{
    ("Continue routing completes through default path", ContinueRoutingCompletes),
    ("Next routing overrides default path", NextRoutingOverridesDefault),
    ("Violations accumulate", ViolationsAccumulate),
    ("Fail fast stops on error", FailFastStopsOnError),
    ("Warnings do not trigger fail fast", WarningDoesNotTriggerFailFast),
    ("Missing node returns fatal", MissingNodeReturnsFatal),
    ("Max steps returns fatal", MaxStepsReturnsFatal),
    ("FlowBuilder linear flow works", FlowBuilderLinearFlowWorks),
    ("FlowBuilder duplicate edge fails", FlowBuilderDuplicateEdgeFails),
    ("FlowBuilder missing start fails", FlowBuilderMissingStartFails),
    ("FlowBuilder missing target fails", FlowBuilderMissingTargetFails),
    ("NodeScope DSL works", NodeScopeDslWorks),
    ("TOML workflow loads and executes", TomlWorkflowLoadsAndExecutes),
    ("TOML route targets are validated", TomlRouteTargetsAreValidated),
    ("TOML end nodes can omit handlers", TomlEndNodesCanOmitHandlers)
};

foreach (var (name, test) in tests)
{
    test();
    Console.WriteLine($"PASS {name}");
}

static void ContinueRoutingCompletes()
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
    var completed = AssertIs<ExecutionResult<IntContext>.CompletedResult>(result);
    AssertEqual(30, completed.Context.Value);
}

static void NextRoutingOverridesDefault()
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

    var completed = AssertIs<ExecutionResult<PathContext>.CompletedResult>(
        new WorkflowEngine().Execute(workflow, new PathContext()));

    AssertSequence(["start", "branch"], completed.Context.Visited);
}

static void ViolationsAccumulate()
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

    var completed = AssertIs<ExecutionResult<PathContext>.CompletedResult>(
        new WorkflowEngine().Execute(workflow, new PathContext()));

    AssertSequence(["WARN_1", "ERR_1"], completed.Violations.Select(v => v.Code).ToArray());
}

static void FailFastStopsOnError()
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

    var failed = AssertIs<ExecutionResult<PathContext>.ValidationFailedResult>(
        new WorkflowEngine(new EngineConfig(FailFastOnError: true)).Execute(workflow, new PathContext()));

    AssertSequence(["first"], failed.Context.Visited);
    AssertSequence(["ERR_1"], failed.Violations.Select(v => v.Code).ToArray());
}

static void WarningDoesNotTriggerFailFast()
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

    var completed = AssertIs<ExecutionResult<PathContext>.CompletedResult>(
        new WorkflowEngine(new EngineConfig(FailFastOnError: true)).Execute(workflow, new PathContext()));

    AssertSequence(["first", "second"], completed.Context.Visited);
}

static void MissingNodeReturnsFatal()
{
    var workflow = new Workflow<IntContext>(
        "missing",
        new Dictionary<string, INode<IntContext>>());

    var fatal = AssertIs<ExecutionResult<IntContext>.FatalResult>(
        new WorkflowEngine().Execute(workflow, new IntContext(1)));

    AssertContains("Node not found: missing", fatal.Error.Message);
}

static void MaxStepsReturnsFatal()
{
    var workflow = new Workflow<IntContext>(
        "loop",
        new Dictionary<string, INode<IntContext>>
        {
            ["loop"] = Node.From<IntContext>(ctx =>
                NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 1 }))
        },
        new Dictionary<string, string> { ["loop"] = "loop" });

    var fatal = AssertIs<ExecutionResult<IntContext>.FatalResult>(
        new WorkflowEngine(new EngineConfig(MaxSteps: 5)).Execute(workflow, new IntContext(0)));

    AssertContains("Max steps exceeded", fatal.Error.Message);
}

static void FlowBuilderLinearFlowWorks()
{
    var flow = FlowBuilder<IntContext>
        .Start("addTen")
        .Node("addTen", ctx =>
            NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 10 }))
        .Then("multiplyByTwo", ctx =>
            NodeOutcome<IntContext>.Stop(ctx with { Value = ctx.Value * 2 }))
        .Build();

    var completed = AssertIs<ExecutionResult<IntContext>.CompletedResult>(
        new WorkflowEngine().Execute(flow, new IntContext(5)));

    AssertEqual(30, completed.Context.Value);
}

static void FlowBuilderDuplicateEdgeFails()
{
    AssertThrows<InvalidOperationException>(() =>
        FlowBuilder<IntContext>
            .Start("a")
            .Node("a", ctx => NodeOutcome<IntContext>.ContinueWith(ctx))
            .Then("b")
            .Then("c"));
}

static void FlowBuilderMissingStartFails()
{
    AssertThrows<InvalidOperationException>(() =>
        FlowBuilder<IntContext>
            .Start("missing")
            .Node("a", ctx => NodeOutcome<IntContext>.Stop(ctx))
            .Build());
}

static void FlowBuilderMissingTargetFails()
{
    AssertThrows<InvalidOperationException>(() =>
        FlowBuilder<IntContext>
            .Start("a")
            .Node("a", ctx => NodeOutcome<IntContext>.ContinueWith(ctx))
            .Then("missing")
            .Build());
}

static void NodeScopeDslWorks()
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

    var completed = AssertIs<ExecutionResult<IntContext>.CompletedResult>(
        new WorkflowEngine().Execute(flow, new IntContext(5)));

    AssertEqual(30, completed.Context.Value);
}

static void TomlWorkflowLoadsAndExecutes()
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

    var completed = AssertIs<ExecutionResult<IntContext>.CompletedResult>(
        new WorkflowEngine().Execute(workflow, new IntContext(5)));

    AssertEqual(30, completed.Context.Value);
}

static void TomlRouteTargetsAreValidated()
{
    const string text = """
workflow = "invalid"
start = "start"

[nodes.start]
handler = "start"

[routes.start.approve]
to = "missing"
""";

    AssertThrows<TomlWorkflowException>(() =>
        TomlWorkflowLoader.Parse(text));
}

static void TomlEndNodesCanOmitHandlers()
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

    var completed = AssertIs<ExecutionResult<PathContext>.CompletedResult>(
        new WorkflowEngine().Execute(workflow, new PathContext()));

    AssertSequence(["start"], completed.Context.Visited);
}

static T AssertIs<T>(object value)
{
    if (value is T typed)
    {
        return typed;
    }

    throw new Exception($"Expected {typeof(T).Name}, got {value.GetType().Name}");
}

static void AssertEqual<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new Exception($"Expected {expected}, got {actual}");
    }
}

static void AssertSequence<T>(IReadOnlyList<T> expected, IReadOnlyList<T> actual)
{
    if (!expected.SequenceEqual(actual))
    {
        throw new Exception($"Expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]");
    }
}

static void AssertContains(string expected, string actual)
{
    if (!actual.Contains(expected, StringComparison.Ordinal))
    {
        throw new Exception($"Expected '{actual}' to contain '{expected}'");
    }
}

static void AssertThrows<TException>(Action action)
    where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }

    throw new Exception($"Expected exception {typeof(TException).Name}");
}

sealed record IntContext(int Value);

sealed record PathContext(IReadOnlyList<string>? Visited = null)
{
    public IReadOnlyList<string> Visited { get; init; } = Visited ?? [];

    public PathContext Add(string value) =>
        this with { Visited = Visited.Concat([value]).ToArray() };
}
