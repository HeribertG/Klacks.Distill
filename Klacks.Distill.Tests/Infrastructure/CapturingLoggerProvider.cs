// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Logger provider that routes every category into one <see cref="LogCapture"/>.
/// </summary>
/// <param name="capture">Receives the recorded entries of all categories</param>
internal sealed class CapturingLoggerProvider(LogCapture capture) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new CapturingLogger<object>(capture, categoryName);

    public void Dispose()
    {
    }
}
