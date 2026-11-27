// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Logger that accepts every level and records the category, the message template, the formatted message and the exception text
/// of each entry.
/// </summary>
/// <param name="capture">Receives the recorded entries</param>
/// <param name="category">Category recorded with each entry; defaults to the full name of <typeparamref name="T"/></param>
internal sealed class CapturingLogger<T>(LogCapture capture, string? category = null) : ILogger<T>
{
    private const string OriginalFormatKey = "{OriginalFormat}";

    private readonly string _category = category ?? typeof(T).FullName ?? typeof(T).Name;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        capture.Record(new LogEntry(
            _category, TemplateOf(state), formatter(state, exception), exception?.ToString(), logLevel >= LogLevel.Error));
    }

    private static string TemplateOf<TState>(TState state) =>
        state is IEnumerable<KeyValuePair<string, object?>> values
            ? values.Where(pair => pair.Key == OriginalFormatKey).Select(pair => pair.Value?.ToString()).FirstOrDefault() ?? string.Empty
            : string.Empty;
}
