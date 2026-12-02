// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Asks a Discourse forum who a user API key belongs to: one read-only request (<c>session/current.json</c>). A failure is a result,
/// never an exception; only a cancellation by the caller propagates. Never logs the host, the key or the identity.
/// </summary>
public interface IDiscourseIdentityLookup
{
    /// <param name="accountId">The account the check belongs to; <see cref="Guid.Empty"/> before the account exists</param>
    /// <param name="host">The normalised forum host</param>
    /// <param name="key">The plain user API key</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<DiscourseIdentityCheck> CheckAsync(Guid accountId, string host, string key, CancellationToken cancellationToken);
}
