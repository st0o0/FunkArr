using Microsoft.Extensions.Logging;

namespace FunkArr.Download.Tests;

internal sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

/// <summary>
/// Records formatted log entries. NSubstitute cannot be used here: <see cref="ILogger.Log{TState}"/> is generic over
/// the internal formatted-values state, so a substitute cannot read back the rendered message.
/// </summary>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    public List<LogEntry> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
}
