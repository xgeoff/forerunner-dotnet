namespace Forerunner.Toml;

public sealed class TomlWorkflowException : Exception
{
    public TomlWorkflowException(string message)
        : base(message)
    {
    }

    public TomlWorkflowException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
