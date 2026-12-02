// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models.Assistant;

namespace Klacks.Distill.Api.Application.Assistant.Actions;

/// <summary>
/// The single open proposal of the installation (one owner, one process), in memory only: a restart drops it. A new proposal replaces
/// the open one; an expired one counts as not open; taking is atomic, so a double click or two tabs execute it once.
/// </summary>
/// <param name="timeProvider">Decides whether the proposal has expired</param>
public sealed class PendingAssistantActionStore(TimeProvider timeProvider) : IPendingAssistantActionStore
{
    private readonly Lock _lock = new();
    private PendingAssistantAction? _open;

    public Guid? Open(PendingAssistantAction action)
    {
        lock (_lock)
        {
            var replaced = Live()?.Id;
            _open = action;
            return replaced;
        }
    }

    public PendingAssistantAction? Current()
    {
        lock (_lock)
        {
            return Live();
        }
    }

    public PendingAssistantAction? TryTake(Guid id)
    {
        lock (_lock)
        {
            var open = Live();
            if (open is null || open.Id != id)
            {
                return null;
            }

            _open = null;
            return open;
        }
    }

    public Guid? Cancel()
    {
        lock (_lock)
        {
            var open = Live();
            _open = null;
            return open?.Id;
        }
    }

    public bool Cancel(Guid id)
    {
        lock (_lock)
        {
            if (Live()?.Id != id)
            {
                return false;
            }

            _open = null;
            return true;
        }
    }

    private PendingAssistantAction? Live()
    {
        if (_open is not null && _open.ExpiresUtc <= timeProvider.GetUtcNow().UtcDateTime)
        {
            _open = null;
        }

        return _open;
    }
}
