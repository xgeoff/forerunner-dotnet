using Forerunner.Core;
using Tomlyn;
using Tomlyn.Model;

namespace Forerunner.Toml;

public static class TomlWorkflowLoader
{
    public static TomlWorkflowDefinition Parse(string text)
    {
        TomlTable model;

        try
        {
            model = global::Tomlyn.Toml.ToModel(text);
        }
        catch (Exception ex)
        {
            throw new TomlWorkflowException("Invalid workflow TOML.", ex);
        }

        var workflowName = ReadOptionalString(model, "workflow") ?? "unnamed";
        var startNode = ReadRequiredString(model, "start");
        var nodes = ReadNodes(ReadRequiredTable(model, "nodes"));
        var continueTo = ReadContinue(model);
        var routes = ReadRoutes(model);

        var definition = new TomlWorkflowDefinition(
            workflowName,
            startNode,
            nodes,
            continueTo,
            routes);

        Validate(definition);
        return definition;
    }

    public static Workflow<TContext> Load<TContext>(
        string text,
        IReadOnlyDictionary<string, INode<TContext>> handlers)
    {
        var definition = Parse(text);
        var nodes = new Dictionary<string, INode<TContext>>();

        foreach (var (nodeId, node) in definition.Nodes)
        {
            var handlerName = node.Handler ?? nodeId;

            if (handlers.TryGetValue(handlerName, out var handler))
            {
                nodes[nodeId] = handler;
                continue;
            }

            if (IsEndNode(node))
            {
                nodes[nodeId] = Node.From<TContext>(NodeOutcome<TContext>.Stop);
                continue;
            }

            throw new TomlWorkflowException(
                $"Handler '{handlerName}' not found for node '{nodeId}'.");
        }

        return new Workflow<TContext>(
            definition.StartNode,
            nodes,
            definition.Continue);
    }

    public static Workflow<TContext> LoadFile<TContext>(
        string path,
        IReadOnlyDictionary<string, INode<TContext>> handlers)
    {
        return Load(File.ReadAllText(path), handlers);
    }

    private static Dictionary<string, TomlNodeDefinition> ReadNodes(TomlTable table)
    {
        var nodes = new Dictionary<string, TomlNodeDefinition>();

        foreach (var (nodeId, value) in table)
        {
            if (value is not TomlTable nodeTable)
            {
                throw new TomlWorkflowException($"Node '{nodeId}' must be a table.");
            }

            nodes[nodeId] = new TomlNodeDefinition(
                nodeId,
                ReadOptionalString(nodeTable, "label"),
                ReadOptionalString(nodeTable, "handler"),
                ReadOptionalString(nodeTable, "type") ?? "task");
        }

        return nodes;
    }

    private static Dictionary<string, string> ReadContinue(TomlTable model)
    {
        if (!model.TryGetValue("continue", out var value))
        {
            return [];
        }

        if (value is not TomlTable table)
        {
            throw new TomlWorkflowException("'continue' must be a table.");
        }

        var continueTo = new Dictionary<string, string>();

        foreach (var (from, to) in table)
        {
            if (to is not string target)
            {
                throw new TomlWorkflowException($"Continue target for '{from}' must be a string.");
            }

            continueTo[from] = target;
        }

        return continueTo;
    }

    private static Dictionary<string, IReadOnlyDictionary<string, TomlRouteDefinition>> ReadRoutes(
        TomlTable model)
    {
        if (!model.TryGetValue("routes", out var value))
        {
            return [];
        }

        if (value is not TomlTable table)
        {
            throw new TomlWorkflowException("'routes' must be a table.");
        }

        var routes = new Dictionary<string, IReadOnlyDictionary<string, TomlRouteDefinition>>();

        foreach (var (nodeId, nodeRoutesValue) in table)
        {
            if (nodeRoutesValue is not TomlTable nodeRoutesTable)
            {
                throw new TomlWorkflowException($"Routes for node '{nodeId}' must be a table.");
            }

            var nodeRoutes = new Dictionary<string, TomlRouteDefinition>();

            foreach (var (routeName, routeValue) in nodeRoutesTable)
            {
                if (routeValue is not TomlTable routeTable)
                {
                    throw new TomlWorkflowException(
                        $"Route '{routeName}' for node '{nodeId}' must be a table.");
                }

                nodeRoutes[routeName] = new TomlRouteDefinition(
                    routeName,
                    ReadRequiredString(routeTable, "to"));
            }

            routes[nodeId] = nodeRoutes;
        }

        return routes;
    }

    private static void Validate(TomlWorkflowDefinition definition)
    {
        if (!definition.Nodes.ContainsKey(definition.StartNode))
        {
            throw new TomlWorkflowException($"Start node '{definition.StartNode}' not found.");
        }

        foreach (var (from, to) in definition.Continue)
        {
            RequireNode(definition, from, $"Continue source node '{from}' not found.");
            RequireNode(definition, to, $"Continue target node '{to}' not found.");
        }

        foreach (var (from, routes) in definition.Routes)
        {
            RequireNode(definition, from, $"Route source node '{from}' not found.");

            foreach (var route in routes.Values)
            {
                RequireNode(
                    definition,
                    route.To,
                    $"Route target node '{route.To}' not found.");
            }
        }
    }

    private static void RequireNode(
        TomlWorkflowDefinition definition,
        string nodeId,
        string message)
    {
        if (!definition.Nodes.ContainsKey(nodeId))
        {
            throw new TomlWorkflowException(message);
        }
    }

    private static TomlTable ReadRequiredTable(TomlTable table, string key)
    {
        if (!table.TryGetValue(key, out var value) || value is not TomlTable result)
        {
            throw new TomlWorkflowException($"Required table '{key}' not found.");
        }

        return result;
    }

    private static string ReadRequiredString(TomlTable table, string key)
    {
        return ReadOptionalString(table, key)
            ?? throw new TomlWorkflowException($"Required string '{key}' not found.");
    }

    private static string? ReadOptionalString(TomlTable table, string key)
    {
        if (!table.TryGetValue(key, out var value))
        {
            return null;
        }

        if (value is string text)
        {
            return text;
        }

        throw new TomlWorkflowException($"'{key}' must be a string.");
    }

    private static bool IsEndNode(TomlNodeDefinition node)
    {
        return string.Equals(node.Type, "end", StringComparison.OrdinalIgnoreCase);
    }
}
