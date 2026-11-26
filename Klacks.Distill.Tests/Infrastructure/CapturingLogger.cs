// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Logger that accepts every level and records the formatted message and the exception text of each entry.
/// </summary>
/// <param name="capture">Receives the recorded entries</param>
internal sealed class CapturingLogger<T>(LogCapture capture) : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        capture.Messages.Add(formatter(state, exception));
        if (logLevel >= LogLevel.Error)
        {
            capture.ErrorCount++;
        }

        if (exception is not null)
        {
            capture.Exceptions.Add(exception.ToString());
        }
    }
}
