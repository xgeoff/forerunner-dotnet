namespace Forerunner.Core;

public sealed record EngineConfig(
    bool FailFastOnError = false,
    int MaxSteps = 10_000);
