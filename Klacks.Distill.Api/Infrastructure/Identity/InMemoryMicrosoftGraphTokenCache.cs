// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Identity;

/// <summary>
/// Process-wide cache of Graph access tokens: its own instance of the mailbox token store, so the lifetime rules are the same and the
/// two kinds of token never mix. Registered as a singleton.
/// </summary>
/// <param name="timeProvider">Clock for the token lifetimes, replaceable in tests</param>
public sealed class InMemoryMicrosoftGraphTokenCache(TimeProvider timeProvider) : IMicrosoftGraphTokenCache
{
    private readonly InMemoryMicrosoftAccessTokenCache _tokens = new(timeProvider);

    public string? TryGet(Guid accountId) => _tokens.TryGet(accountId);

    public void Store(Guid accountId, string accessToken, int? expiresInSeconds) => _tokens.Store(accountId, accessToken, expiresInSeconds);

    public void Forget(Guid accountId) => _tokens.Forget(accountId);
}
