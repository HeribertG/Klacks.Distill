// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Collects everything a <see cref="CapturingLogger{T}"/> writes: the formatted message of every entry and the
/// full text of every logged exception. Safe for concurrent writers (a web host logs from many threads, also after a response
/// has been sent); every read returns a snapshot.
/// </summary>
internal sealed class LogCapture
{
    private readonly Lock _gate = new();
    private readonly List<LogEntry> _entries = [];

    internal IReadOnlyList<LogEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return [.. _entries];
            }
        }
    }

    internal IReadOnlyList<string> Messages => Entries.Select(entry => entry.Message).ToList();

    internal IReadOnlyList<string> Exceptions => Entries.Where(entry => entry.ExceptionText is not null).Select(entry => entry.ExceptionText!).ToList();

    internal int ErrorCount => Entries.Count(entry => entry.IsError);

    internal IEnumerable<string> AllText
    {
        get
        {
            var entries = Entries;
            return entries.Select(entry => entry.Message).Concat(entries.Where(entry => entry.ExceptionText is not null).Select(entry => entry.ExceptionText!)).ToList();
        }
    }

    internal void Record(LogEntry entry)
    {
        lock (_gate)
        {
            _entries.Add(entry);
        }
    }

    internal void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
        }
    }
}
