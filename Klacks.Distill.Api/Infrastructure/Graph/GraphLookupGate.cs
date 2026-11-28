// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Graph;

/// <summary>
/// The process-wide Graph lookup gate behind one lock: per account the send times of the last minute and the end of a throttle. A
/// later wait never shortens an earlier one. Singleton; bounded by the number of accounts that looked something up.
/// </summary>
public sealed class GraphLookupGate : IGraphLookupGate
{
    private const int MinWaitSeconds = 1;

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Queue<DateTime>> _sent = [];
    private readonly Dictionary<Guid, DateTime> _closedUntil = [];

    public int? ClosedForSeconds(Guid accountId, DateTime nowUtc)
    {
        lock (_gate)
        {
            return _closedUntil.TryGetValue(accountId, out var until) && until > nowUtc
                ? (int)Math.Ceiling((until - nowUtc).TotalSeconds)
                : null;
        }
    }

    public bool TryEnter(Guid accountId, DateTime nowUtc)
    {
        lock (_gate)
        {
            if (_closedUntil.TryGetValue(accountId, out var until) && until > nowUtc)
            {
                return false;
            }

            if (!_sent.TryGetValue(accountId, out var times))
            {
                times = new Queue<DateTime>();
                _sent[accountId] = times;
            }

            while (times.Count > 0 && times.Peek() <= nowUtc.AddSeconds(-MailOpenLinkDefaults.LookupWindowSeconds))
            {
                times.Dequeue();
            }

            if (times.Count >= MailOpenLinkDefaults.MaxLookupsPerMinute)
            {
                return false;
            }

            times.Enqueue(nowUtc);
            return true;
        }
    }

    public void Close(Guid accountId, DateTime nowUtc, int? waitSeconds)
    {
        var seconds = Math.Clamp(waitSeconds ?? MailOpenLinkDefaults.DefaultThrottleSeconds, MinWaitSeconds, MailOpenLinkDefaults.MaxRetryAfterSeconds);
        var until = nowUtc.AddSeconds(seconds);
        lock (_gate)
        {
            if (!_closedUntil.TryGetValue(accountId, out var existing) || existing < until)
            {
                _closedUntil[accountId] = until;
            }
        }
    }
}
