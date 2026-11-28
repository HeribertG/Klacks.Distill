// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Microsoft Graph access tokens of the open links, in memory only, one per account, apart from the mailbox tokens so a Graph token
/// never reaches the IMAP login. Refreshing is serialised by the mailbox cache's lock (<see cref="IMicrosoftAccessTokenCache.LockAsync"/>),
/// because both come from the same refresh token. Same lifetime rule: a token is given out until
/// <see cref="MicrosoftMailboxDefaults.AccessTokenSafetyMarginMinutes"/> minutes before its expiry.
/// </summary>
public interface IMicrosoftGraphTokenCache
{
    string? TryGet(Guid accountId);

    void Store(Guid accountId, string accessToken, int? expiresInSeconds);

    void Forget(Guid accountId);
}
