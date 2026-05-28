namespace Forerunner.Core;

public sealed record Violation(
    string Code,
    string Message,
    Severity Severity = Severity.Error)
{
    public static Violation Error(string code, string message) =>
        new(code, message, Severity.Error);

    public static Violation Warning(string code, string message) =>
        new(code, message, Severity.Warning);
}
