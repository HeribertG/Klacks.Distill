// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Asks the public Hacker News API whether a user name exists: one read-only request, no credential. A failure is a result, never an
/// exception; only a cancellation by the caller propagates. Never logs the name.
/// </summary>
public interface IHackerNewsUserLookup
{
    /// <param name="accountId">The account the check belongs to; <see cref="Guid.Empty"/> before the account exists</param>
    /// <param name="userName">The user name, already normalised by <see cref="Domain.Services.HackerNewsUserName"/></param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<HackerNewsUserCheckKind> CheckAsync(Guid accountId, string userName, CancellationToken cancellationToken);
}
