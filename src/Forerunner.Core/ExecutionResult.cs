namespace Forerunner.Core;

public abstract record ExecutionResult<TContext>
{
    public abstract TResult Fold<TResult>(
        Func<CompletedResult, TResult> onCompleted,
        Func<ValidationFailedResult, TResult> onValidationFailed,
        Func<FatalResult, TResult> onFatal);

    public sealed record CompletedResult(
        TContext Context,
        IReadOnlyList<Violation> Violations) : ExecutionResult<TContext>
    {
        public override TResult Fold<TResult>(
            Func<CompletedResult, TResult> onCompleted,
            Func<ValidationFailedResult, TResult> onValidationFailed,
            Func<FatalResult, TResult> onFatal) =>
            onCompleted(this);
    }

    public sealed record ValidationFailedResult(
        TContext Context,
        IReadOnlyList<Violation> Violations) : ExecutionResult<TContext>
    {
        public override TResult Fold<TResult>(
            Func<CompletedResult, TResult> onCompleted,
            Func<ValidationFailedResult, TResult> onValidationFailed,
            Func<FatalResult, TResult> onFatal) =>
            onValidationFailed(this);
    }

    public sealed record FatalResult(
        TContext Context,
        Exception Error,
        IReadOnlyList<Violation> Violations) : ExecutionResult<TContext>
    {
        public override TResult Fold<TResult>(
            Func<CompletedResult, TResult> onCompleted,
            Func<ValidationFailedResult, TResult> onValidationFailed,
            Func<FatalResult, TResult> onFatal) =>
            onFatal(this);
    }
}
