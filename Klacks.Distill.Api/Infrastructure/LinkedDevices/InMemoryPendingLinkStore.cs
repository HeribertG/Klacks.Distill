// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The pending links in memory, at most <see cref="LinkedDeviceDefaults.MaxPendingLinks"/> unfinished at a time. Singleton. A restart
/// forgets every link (its helper ended with Distill; its folder stays until the next link of that account or removal).
/// </summary>
public sealed class InMemoryPendingLinkStore : IPendingLinkStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, PendingLink> _links = [];

    public bool TryAdd(PendingLink link)
    {
        lock (_gate)
        {
            if (_links.Values.Count(existing => !existing.IsFinished) >= LinkedDeviceDefaults.MaxPendingLinks)
            {
                return false;
            }

            _links[link.Id] = link;
            return true;
        }
    }

    public PendingLink? Find(Guid linkId)
    {
        lock (_gate)
        {
            return _links.GetValueOrDefault(linkId);
        }
    }

    public IReadOnlyList<PendingLink> All()
    {
        lock (_gate)
        {
            return [.. _links.Values];
        }
    }

    public void Remove(Guid linkId)
    {
        lock (_gate)
        {
            _links.Remove(linkId);
        }
    }
}
