namespace FunkArr.Messages.Scoring.History;

public sealed record FilterNodeTrace(
    FilterField? Field,
    FilterOp? Op,
    string? ExpectedValue,
    string? ActualValue,
    bool Passed,
    bool Skipped,
    FilterGroupTrace? Group);
