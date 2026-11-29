// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The links in progress, in memory only (design D9: one pending link at a time). A finished link stays findable until it is removed.
/// </summary>
public interface IPendingLinkStore
{
    /// <returns>False when an unfinished link exists already (at most <c>MaxPendingLinks</c>); nothing is stored then</returns>
    bool TryAdd(PendingLink link);

    PendingLink? Find(Guid linkId);

    IReadOnlyList<PendingLink> All();

    void Remove(Guid linkId);
}
