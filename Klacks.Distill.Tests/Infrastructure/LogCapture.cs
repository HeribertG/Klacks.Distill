// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Collects everything a <see cref="CapturingLogger{T}"/> writes: the formatted message of every entry and the
/// full text of every logged exception.
/// </summary>
internal sealed class LogCapture
{
    internal List<string> Messages { get; } = [];

    internal List<string> Exceptions { get; } = [];

    internal int ErrorCount { get; set; }

    internal IEnumerable<string> AllText => Messages.Concat(Exceptions);
}
