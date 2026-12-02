// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// Checks who a Discourse user API key belongs to with one <c>session/current.json</c> request of the read client: a readable user is
/// Found, a refused key (403 <c>invalid_access</c>, 401, a key of the wrong shape) is KeyRefused, a rate limit carries its seconds,
/// anything else is Unavailable.
/// </summary>
/// <param name="client">The read-only Discourse client</param>
public sealed class DiscourseIdentityLookup(DiscourseApiClient client) : IDiscourseIdentityLookup
{
    public async Task<DiscourseIdentityCheck> CheckAsync(Guid accountId, string host, string key, CancellationToken cancellationToken)
    {
        var result = await client.MeAsync(accountId, host, key, cancellationToken);
        return result.Kind switch
        {
            NetworkCallKind.Ok when result.Value is { } identity => new DiscourseIdentityCheck(DiscourseIdentityCheckKind.Found, identity),
            NetworkCallKind.SignInRequired => new DiscourseIdentityCheck(DiscourseIdentityCheckKind.KeyRefused),
            NetworkCallKind.RateLimited => new DiscourseIdentityCheck(DiscourseIdentityCheckKind.RateLimited, RetryAfterSeconds: result.RetryAfterSeconds),
            _ => new DiscourseIdentityCheck(DiscourseIdentityCheckKind.Unavailable),
        };
    }
}
