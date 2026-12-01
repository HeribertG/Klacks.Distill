// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Checks a Mastodon access token at the owner's instance: whether the application the token belongs to is registered with read
/// scopes only, who the token belongs to, and whether it may read the notifications. Read-only; a failure is a result, never an
/// exception; only a cancellation by the caller propagates. Never logs the token.
/// </summary>
public interface IMastodonTokenVerifier
{
    /// <param name="accountId">The account the check belongs to; <see cref="Guid.Empty"/> before the account exists</param>
    /// <param name="host">The instance host, already normalised by <see cref="Domain.Services.NetworkHostRule"/></param>
    /// <param name="token">The trimmed access token</param>
    /// <param name="cancellationToken">Cancels the calls</param>
    Task<MastodonTokenCheck> VerifyAsync(Guid accountId, string host, string token, CancellationToken cancellationToken);
}
