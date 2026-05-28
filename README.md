# Forerunner for .NET

Forerunner for .NET is a small, deterministic workflow engine for C# and other
.NET languages. It is a native .NET port of the Forerunner workflow model, with
an API shaped around C# records, delegates, dictionaries, and ordinary classes.

Forerunner is designed for business rules, validation flows, underwriting flows,
approval chains, and other graph-shaped execution problems where the workflow
definition should stay explicit and testable.

## Design Goals

- Deterministic graph execution
- Strongly typed context propagation
- Explicit routing with `Continue`, `Next`, `Stop`, and `Fatal`
- Structured violation accumulation with `Warning` and `Error`
- Optional fail-fast validation behavior
- Stateless execution engine
- No inheritance requirement for workflows
- TOML workflow definitions with C# handler registration

Forerunner separates three concerns:

- Node behavior: C# code that performs work.
- Graph topology: node keys and routing relationships.
- Execution policy: engine configuration such as fail-fast behavior and max steps.

## Project Layout

```text
forerunner-dotnet/
  src/
    Forerunner.Core/
    Forerunner.Toml/
  tests/
    Forerunner.Core.Tests/
  docs/
  Forerunner.sln
```

`Forerunner.Core` contains the runtime engine, workflow model, outcomes,
violations, and fluent builder.

`Forerunner.Toml` contains TOML parsing, graph validation, and loading from a
handler registry into a typed `Workflow<TContext>`.

`Forerunner.Core.Tests` contains xUnit tests for the core engine, builder, and
TOML loader.

## Runtime Requirements

The library packages target `net8.0`.

Applications targeting .NET 8 or later can consume the packages. The current
local test project targets `net10.0` only because this development machine has
the .NET 10 runtime installed.

## Installation

Packages are not published yet. Once published, the intended package split is:

```bash
dotnet add package Forerunner.Core
dotnet add package Forerunner.Toml
```

For local development, reference the projects directly from the solution.

## Context (`TContext`)

`TContext` is the workflow context type. It can be any arbitrary type you define:
a record, class, DTO, domain object, or immutable state object.

Each node receives the current context and returns a `NodeOutcome<TContext>` with
the next context. For deterministic and thread-safe behavior, prefer immutable
context objects and create a new context instance per execution.

Example:

```csharp
public sealed record PolicyContext(
    int Score,
    decimal Premium,
    bool Approved = false);
```

## Core Components

### Workflow

`Workflow<TContext>` is the graph definition.

```csharp
var workflow = new Workflow<IntContext>(
    "addTen",
    nodes,
    continueTo);
```

It contains:

- `StartNode`: the first node to execute.
- `Nodes`: a map of node id to node behavior.
- `ContinueTo`: default routing used when a node returns `Continue`.

`Workflow<TContext>` is a value definition. Prefer composition and factory
methods over subclassing.

### Node

`INode<TContext>` represents executable node behavior.

```csharp
public interface INode<TContext>
{
    NodeOutcome<TContext> Execute(TContext context);
}
```

For delegate-based nodes, use `Node.From(...)`:

```csharp
var node = Node.From<IntContext>(ctx =>
    NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 1 }));
```

For reusable rule classes:

```csharp
public sealed class ApprovePolicyRule : INode<PolicyContext>
{
    public NodeOutcome<PolicyContext> Execute(PolicyContext context)
    {
        return context.Score >= 700
            ? NodeOutcome<PolicyContext>.Next(context with { Approved = true }, "price")
            : NodeOutcome<PolicyContext>.Next(context, "manualReview");
    }
}
```

### NodeOutcome

`NodeOutcome<TContext>` controls what happens after a node executes.

- `ContinueWith(context)`: update context and follow `ContinueTo` routing.
- `Next(context, nextNodeId)`: update context and jump to a specific node.
- `Stop(context)`: terminate successfully.
- `Fatal(context, exception)`: terminate with a fatal error.

`Continue` at the end of a graph also terminates successfully. A node does not
have to return `Stop` if there is no default route from that node.

### Violations

`Violation` represents a validation issue produced during execution.

```csharp
Violation.Warning("LOW_SCORE", "Policy score is below preferred threshold")
Violation.Error("MISSING_FIELD", "Required field is missing")
```

Violations are accumulated in execution order. By default, the engine continues
even when violations are present. If `FailFastOnError` is enabled, the first
`Error` violation causes execution to return `ValidationFailed`.

Warning violations do not trigger fail-fast.

### WorkflowEngine

`WorkflowEngine` is a stateless executor.

```csharp
var engine = new WorkflowEngine();
var result = engine.Execute(workflow, initialContext);
```

The engine is not bound to a workflow. A single instance can execute any number
of different `Workflow<TContext>` definitions.

### EngineConfig

Configure the engine by passing `EngineConfig` to the constructor.

```csharp
var engine = new WorkflowEngine(
    new EngineConfig(
        FailFastOnError: true,
        MaxSteps: 1_000));
```

Options:

- `FailFastOnError`: return `ValidationFailed` after the first error violation.
- `MaxSteps`: protect against infinite loops.

## Object-Based Workflow Example

```csharp
using Forerunner.Core;

public sealed record IntContext(int Value);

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
```

## Fluent Builder Example

```csharp
var workflow = FlowBuilder<IntContext>
    .Start("addTen")
    .Node("addTen", ctx =>
        NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 10 }))
    .Then("multiplyByTwo", ctx =>
        NodeOutcome<IntContext>.Stop(ctx with { Value = ctx.Value * 2 }))
    .Build();
```

`.Then(...)` defines the default route used by `Continue`.

Dynamic routing is still handled by `NodeOutcome.Next(...)`:

```csharp
var workflow = FlowBuilder<PolicyContext>
    .Start("underwrite")
    .Node("underwrite", ctx =>
        ctx.Score >= 700
            ? NodeOutcome<PolicyContext>.Next(ctx, "price")
            : NodeOutcome<PolicyContext>.Next(ctx, "manualReview"))
    .Then("manualReview")
    .Node("price", ctx =>
        NodeOutcome<PolicyContext>.Stop(ctx))
    .Node("manualReview", ctx =>
        NodeOutcome<PolicyContext>.Stop(ctx))
    .Build();
```

## DSL Sugar

`FlowBuilder<TContext>` also supports a small node scope API:

```csharp
var workflow = FlowBuilder<IntContext>
    .Start("addTen")
    .Node("addTen", node =>
    {
        node.ContinueWith(ctx => ctx with { Value = ctx.Value + 10 });
    })
    .Then("multiplyByTwo", node =>
    {
        node.Stop(ctx => ctx with { Value = ctx.Value * 2 });
    })
    .Build();
```

The scope methods produce the same `NodeOutcome<TContext>` values as the direct
factory methods.

## Handling Results

`ExecutionResult<TContext>` is a discriminated result hierarchy.

```csharp
var result = new WorkflowEngine().Execute(workflow, new IntContext(5));

switch (result)
{
    case ExecutionResult<IntContext>.CompletedResult completed:
        Console.WriteLine($"Completed: {completed.Context.Value}");
        break;

    case ExecutionResult<IntContext>.ValidationFailedResult failed:
        Console.WriteLine($"Validation failed: {failed.Violations.Count}");
        break;

    case ExecutionResult<IntContext>.FatalResult fatal:
        Console.WriteLine($"Fatal: {fatal.Error.Message}");
        break;
}
```

You can also use `Fold`:

```csharp
result.Fold(
    completed =>
    {
        Console.WriteLine($"Completed: {completed.Context}");
        return 0;
    },
    failed =>
    {
        Console.WriteLine($"Validation failed: {failed.Violations.Count}");
        return 1;
    },
    fatal =>
    {
        Console.WriteLine($"Fatal: {fatal.Error.Message}");
        return 2;
    });
```

## TOML Workflows

TOML workflow files describe graph topology and node metadata. Node behavior
stays in C# and is supplied through a handler registry.

```toml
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
```

Load the TOML into a typed workflow:

```csharp
using Forerunner.Core;
using Forerunner.Toml;

public sealed record IntContext(int Value);

var text = File.ReadAllText("workflow.toml");

var handlers = new Dictionary<string, INode<IntContext>>
{
    ["addTen"] = Node.From<IntContext>(ctx =>
        NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 10 })),
    ["multiplyByTwo"] = Node.From<IntContext>(ctx =>
        NodeOutcome<IntContext>.Stop(ctx with { Value = ctx.Value * 2 }))
};

var workflow = TomlWorkflowLoader.Load(text, handlers);
var result = new WorkflowEngine().Execute(workflow, new IntContext(5));
```

### TOML Schema

- `workflow`: optional workflow display name. Defaults to `unnamed`.
- `start`: required start node identifier.
- `[nodes.<id>]`: required node definition table.
- `nodes.<id>.label`: optional display label.
- `nodes.<id>.handler`: optional handler key. If omitted, the node id is used.
- `nodes.<id>.type`: optional metadata type. Defaults to `task`.
- `[continue]`: optional default routing for `Continue` outcomes.
- `[routes.<node>.<route>]`: optional route metadata for validating dynamic `Next` targets.

Example route metadata:

```toml
[routes.underwrite.approve]
to = "issue"
```

Runtime branching remains C# behavior:

```csharp
Node.From<PolicyContext>(ctx =>
    ctx.Approved
        ? NodeOutcome<PolicyContext>.Next(ctx, "issue")
        : NodeOutcome<PolicyContext>.Next(ctx, "reject"))
```

The route table is metadata. It lets tooling and validation confirm referenced
targets exist without moving business logic into TOML.

## Reusable Workflow Definitions

Workflows are simple value definitions and do not require inheritance. Define
reusable workflows with composition:

```csharp
public static class PolicyWorkflows
{
    public static Workflow<PolicyContext> Default()
    {
        return new Workflow<PolicyContext>(
            "underwrite",
            new Dictionary<string, INode<PolicyContext>>
            {
                ["underwrite"] = new ApprovePolicyRule(),
                ["price"] = Node.From<PolicyContext>(ctx =>
                    NodeOutcome<PolicyContext>.Stop(ctx))
            },
            new Dictionary<string, string>
            {
                ["underwrite"] = "price"
            });
    }
}
```

## Thread Safety

Forerunner is thread-safe and reentrant when each execution receives its own
context instance.

- `Workflow<TContext>` is immutable after construction.
- `WorkflowEngine` is stateless.
- `WorkflowEngine.Execute(...)` uses method-local execution state.
- `NodeOutcome<TContext>` and `ExecutionResult<TContext>` are immutable records.

The engine does not use global state, caching, or shared mutable data.

## Build, Test, and Pack

```bash
dotnet build
dotnet test
dotnet pack --configuration Release
```

Generated packages:

```text
src/Forerunner.Core/bin/Release/Forerunner.Core.0.1.0.nupkg
src/Forerunner.Toml/bin/Release/Forerunner.Toml.0.1.0.nupkg
```

## License

MIT License. See `LICENSE`.
