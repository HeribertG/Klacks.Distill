// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Checks a Slack user token with <c>auth.test</c> and one probe per method family (conversations, search, users) to find missing
/// scopes. Read-only; a failure is a result, never an exception; only a cancellation by the caller propagates. Never logs the token.
/// </summary>
public interface ISlackTokenVerifier
{
    /// <param name="accountId">The account the check paces under; <see cref="Guid.Empty"/> before the account exists</param>
    /// <param name="userToken">The trimmed user token</param>
    /// <param name="cancellationToken">Cancels the calls</param>
    Task<SlackTokenCheck> VerifyAsync(Guid accountId, string userToken, CancellationToken cancellationToken);
}
