# Forerunner for .NET

Forerunner for .NET is a C# port of the core Forerunner workflow engine.

It is intentionally small:

- deterministic graph execution
- immutable context propagation
- explicit routing with `Continue`, `Next`, `Stop`, and `Fatal`
- structured violation accumulation
- optional fail-fast validation behavior

## Project Layout

```text
forerunner-dotnet/
  src/
    Forerunner.Core/
    Forerunner.Toml/
  tests/
    Forerunner.Core.Tests/
  Forerunner.sln
```

`Forerunner.Core` contains the engine, model types, and fluent builder.

`Forerunner.Toml` contains TOML parsing, graph validation, and loading from a
handler registry into a typed `Workflow<TContext>`.

The test project is a dependency-free console runner so the initial port does
not require external test packages.

## Quick Example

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

## Fluent Builder

```csharp
var workflow = FlowBuilder<IntContext>
    .Start("addTen")
    .Node("addTen", ctx =>
        NodeOutcome<IntContext>.ContinueWith(ctx with { Value = ctx.Value + 10 }))
    .Then("multiplyByTwo", ctx =>
        NodeOutcome<IntContext>.Stop(ctx with { Value = ctx.Value * 2 }))
    .Build();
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

Runtime branching is still handled by C# node behavior:

```csharp
Node.From<Policy>(ctx =>
    ctx.Approved
        ? NodeOutcome<Policy>.Next(ctx, "issue")
        : NodeOutcome<Policy>.Next(ctx, "reject"))
```

The route table is intentionally metadata. It allows tooling and validation to
confirm that referenced targets exist without moving business logic into TOML.

## Running

```bash
dotnet build
dotnet run --project tests/Forerunner.Core.Tests
```

## Scope

This port currently includes the core engine, fluent builder, and TOML loading.
The web editor remains independent and can emit TOML consumed by both the JVM
and .NET implementations.
