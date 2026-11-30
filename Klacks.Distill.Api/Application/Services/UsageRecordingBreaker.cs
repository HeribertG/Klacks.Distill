// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The process-wide memory of token usage that could not be stored (registered as a singleton; a pass is a scope of its own, so this
/// state outlives a pass but not a restart). Two jobs. The tally: the tokens of every model call whose usage write failed are kept per
/// day and added to the stored usage when the budget is checked, so the daily budget still stops spending within the process lifetime.
/// The breaker: after <see cref="PipelineDefaults.FailedUsageWritesBeforeModelGateCloses"/> usage writes after a model call that failed
/// in a row, <see cref="GateClosed"/> is true and the pass makes no model call (the messages take the provider-unavailable path). Only a
/// write after a real model call counts toward that number; the probe at the start of a pass never adds to it, so it decides only
/// whether a closed gate opens. Any usage write that succeeds (the probe or a write after a call) opens the gate again; a probe that
/// stored the tally of a day removes that day from the tally.
/// </summary>
public sealed class UsageRecordingBreaker
{
    private readonly Lock _gate = new();
    private readonly Dictionary<DateOnly, UnwrittenUsage> _unwritten = [];
    private readonly Dictionary<DateOnly, int> _unwrittenWebSearches = [];
    private int _failedWritesInARow;

    /// <summary>
    /// True while no model call may be made: the last usage writes after a model call failed often enough in a row and no usage write
    /// succeeded since.
    /// </summary>
    public bool GateClosed
    {
        get
        {
            lock (_gate)
            {
                return _failedWritesInARow >= PipelineDefaults.FailedUsageWritesBeforeModelGateCloses;
            }
        }
    }

    /// <summary>
    /// True when the probe at the start of a pass has something to decide or to store: the gate is closed, or tokens wait in the tally.
    /// </summary>
    public bool NeedsProbe
    {
        get
        {
            lock (_gate)
            {
                return _failedWritesInARow >= PipelineDefaults.FailedUsageWritesBeforeModelGateCloses || _unwritten.Count > 0;
            }
        }
    }

    /// <param name="day">The installation's day</param>
    /// <returns>Input and output tokens of that day whose usage could not be stored</returns>
    public int UnwrittenTokens(DateOnly day)
    {
        lock (_gate)
        {
            return _unwritten.TryGetValue(day, out var usage) ? TokenCount.Sum(usage.InputTokens, usage.OutputTokens) : 0;
        }
    }

    /// <returns>A copy of the tally, one entry per day</returns>
    public IReadOnlyList<UnwrittenUsage> Unwritten()
    {
        lock (_gate)
        {
            return _unwritten.Values.ToList();
        }
    }

    /// <summary>
    /// The usage write after a model call failed: its tokens go into the tally and the failure counts toward closing the gate.
    /// </summary>
    public void RecordFailedWrite(DateOnly day, int inputTokens, int outputTokens)
    {
        lock (_gate)
        {
            var known = _unwritten.GetValueOrDefault(day) ?? new UnwrittenUsage(day, 0, 0);
            _unwritten[day] = known with
            {
                InputTokens = TokenCount.Sum(known.InputTokens, inputTokens),
                OutputTokens = TokenCount.Sum(known.OutputTokens, outputTokens),
            };
            _failedWritesInARow++;
        }
    }

    /// <param name="day">The installation's day</param>
    /// <returns>Web searches of that day whose usage could not be stored (kept in memory only; the probe does not store them)</returns>
    public int UnwrittenWebSearches(DateOnly day)
    {
        lock (_gate)
        {
            return _unwrittenWebSearches.GetValueOrDefault(day);
        }
    }

    /// <summary>
    /// The usage write after a web search failed: like <see cref="RecordFailedWrite"/>, and the search itself is counted for the day, so
    /// the day cap still holds.
    /// </summary>
    public void RecordFailedWebSearchWrite(DateOnly day, int inputTokens, int outputTokens)
    {
        lock (_gate)
        {
            RecordFailedWrite(day, inputTokens, outputTokens);
            _unwrittenWebSearches[day] = _unwrittenWebSearches.GetValueOrDefault(day) + 1;
        }
    }

    /// <summary>
    /// A usage write succeeded; when it stored tokens of the tally (<paramref name="stored"/>), they leave it.
    /// </summary>
    public void RecordSucceededWrite(UnwrittenUsage? stored = null)
    {
        lock (_gate)
        {
            _failedWritesInARow = 0;
            if (stored is null || !_unwritten.TryGetValue(stored.Day, out var known))
            {
                return;
            }

            var left = known with
            {
                InputTokens = known.InputTokens - stored.InputTokens,
                OutputTokens = known.OutputTokens - stored.OutputTokens,
            };
            if (left.InputTokens <= 0 && left.OutputTokens <= 0)
            {
                _unwritten.Remove(stored.Day);
            }
            else
            {
                _unwritten[stored.Day] = left;
            }
        }
    }
}
