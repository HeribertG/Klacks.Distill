// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Remembers, in memory of this process only, whether each of the last <see cref="SpeechCleanupServiceLimits.SlowWindow"/> cleanups
/// that reached the service ran into the time limit. The settings show a hint while at least
/// <see cref="SpeechCleanupServiceLimits.SlowThreshold"/> of them did. It never switches the cleanup off; a restart forgets it.
/// </summary>
public sealed class SpeechCleanupSlownessTally
{
    private readonly Queue<bool> _recent = new();
    private readonly Lock _gate = new();

    /// <param name="timedOut">True when the cleanup ran into the time limit</param>
    public void Record(bool timedOut)
    {
        lock (_gate)
        {
            _recent.Enqueue(timedOut);
            while (_recent.Count > SpeechCleanupServiceLimits.SlowWindow)
            {
                _recent.Dequeue();
            }
        }
    }

    public bool OftenSlow
    {
        get
        {
            lock (_gate)
            {
                return _recent.Count(timedOut => timedOut) >= SpeechCleanupServiceLimits.SlowThreshold;
            }
        }
    }
}
