// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Process-wide store of pending Microsoft sign-ins behind one lock. Registered as a singleton; it depends on nothing scoped.
/// </summary>
public sealed class InMemoryPendingSignInStore : IPendingSignInStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, PendingMicrosoftSignIn> _signIns = [];

    public bool TryAdd(PendingMicrosoftSignIn signIn, DateTime nowUtc)
    {
        lock (_gate)
        {
            var expired = _signIns.Values.Where(entry => entry.ExpiresUtc <= nowUtc).Select(entry => entry.Id).ToList();
            foreach (var id in expired)
            {
                _signIns.Remove(id);
            }

            if (_signIns.Count >= MicrosoftMailboxDefaults.MaxPendingSignIns)
            {
                return false;
            }

            _signIns[signIn.Id] = signIn;
            return true;
        }
    }

    public PendingMicrosoftSignIn? Find(Guid signInId)
    {
        lock (_gate)
        {
            return _signIns.GetValueOrDefault(signInId);
        }
    }

    public bool TryReservePoll(Guid signInId, DateTime nowUtc)
    {
        lock (_gate)
        {
            if (!_signIns.TryGetValue(signInId, out var signIn) || nowUtc < signIn.NextPollUtc)
            {
                return false;
            }

            signIn.NextPollUtc = nowUtc.AddSeconds(signIn.IntervalSeconds);
            return true;
        }
    }

    public void SlowDown(Guid signInId)
    {
        lock (_gate)
        {
            if (_signIns.TryGetValue(signInId, out var signIn))
            {
                signIn.IntervalSeconds += MicrosoftMailboxDefaults.SlowDownStepSeconds;
                signIn.NextPollUtc = signIn.NextPollUtc.AddSeconds(MicrosoftMailboxDefaults.SlowDownStepSeconds);
            }
        }
    }

    public void Remove(Guid signInId)
    {
        lock (_gate)
        {
            _signIns.Remove(signInId);
        }
    }
}
