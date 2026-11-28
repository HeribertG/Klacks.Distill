// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Produces the Graph access token of a Microsoft mailbox's open links. A broken secret, a refused consent or an unreachable
/// Microsoft is a status, never an exception; only a cancellation by the caller propagates.
/// </summary>
public interface IMicrosoftGraphTokenResolver
{
    Task<GraphTokenResolution> ResolveAsync(SourceAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Drops the cached Graph token after Graph refused it (401), so the next click refreshes.
    /// </summary>
    void Discard(Guid accountId);

    /// <summary>
    /// Marks the open links for renewal after Graph answered 403 to <paramref name="forbidden"/>, inside the account's refresh lock and
    /// conditional on the stored secret that token came from: a newer sign-in (a fresh open-link setup) is never marked by a refusal of
    /// an older token. Drops the cached Graph token. Never sets "needs sign-in".
    /// </summary>
    /// <param name="accountId">The account</param>
    /// <param name="forbidden">The resolution whose access token Graph refused</param>
    /// <param name="cancellationToken">Cancels the wait for the lock</param>
    Task MarkNeedsRenewalAsync(Guid accountId, GraphTokenResolution forbidden, CancellationToken cancellationToken);
}
