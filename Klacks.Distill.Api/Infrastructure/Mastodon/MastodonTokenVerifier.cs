// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// Checks an access token, one allow-listed GET per step. A token that is not well-formed is refused before anything is sent. Then
/// the application the token belongs to is asked for its registered scopes: any scope that is not read-only
/// (<see cref="MastodonScopeRule"/>) makes the token <c>WritableToken</c> and the check stops; an answer without scopes, or a 403
/// (an older server wants a read scope for this call), an empty list, or a <c>scopes</c> member that is not a complete list of
/// strings (absent, <c>null</c>, a number, an object, or an array with a non-string element) is "not provable": the check goes on,
/// the allow-list of the client then being the only guard, and <see cref="MastodonTokenCheck.ScopesProven"/> is false so that the
/// owner is told. A token is never refused for being "not provable". Then the identity and a one-notification probe of the list are both asked. A 403 on either of them means a
/// missing scope only when the application check was answered (the same token, host and user agent were accepted one request
/// earlier, so the refusal is about the scope): <c>profile</c> for the identity and <c>read:notifications</c> for the list, both
/// named when both were refused. Without an answered application check a 403 cannot be told from a firewall and is
/// <c>Unavailable</c>. A 401 refuses the token, a 429 limits (with the seconds), any other failure is <c>Unavailable</c>. The
/// scope names are Distill's own, never the instance's text.
/// </summary>
/// <param name="client">The read-only Mastodon client</param>
/// <param name="logger">Logs the one not-provable case without content</param>
public sealed class MastodonTokenVerifier(MastodonApiClient client, ILogger<MastodonTokenVerifier> logger) : IMastodonTokenVerifier
{
    public async Task<MastodonTokenCheck> VerifyAsync(Guid accountId, string host, string token, CancellationToken cancellationToken)
    {
        if (!MastodonTokenRules.IsToken(token))
        {
            return MastodonTokenCheck.Refused();
        }

        var app = await client.AppScopesAsync(accountId, host, token, cancellationToken);
        var appProven = app.Kind == NetworkCallKind.Ok;
        if (app.IsOk && MastodonScopeRule.WritableScopes(app.Value.Names) is { Count: > 0 } writable)
        {
            return MastodonTokenCheck.Writable(writable);
        }

        if (!appProven && app.Kind != NetworkCallKind.Forbidden)
        {
            return FromFailure(app.Kind, app.RetryAfterSeconds);
        }

        var scopesProven = app.Value is { Complete: true, Names.Count: > 0 };
        if (!scopesProven)
        {
            logger.LogInformation(
                "Mastodon token check for source account {AccountId}: {Result}", accountId, MastodonApiConstants.ScopesNotProvableLabel);
        }

        var identity = await client.VerifyAccountAsync(accountId, host, token, cancellationToken);
        if (identity.Kind != NetworkCallKind.Ok && identity.Kind != NetworkCallKind.Forbidden)
        {
            return FromFailure(identity.Kind, identity.RetryAfterSeconds);
        }

        var ownId = identity.Value?.AccountId ?? string.Empty;
        var list = await client.ListMentionsAsync(accountId, host, token, null, null, ownId, MastodonDefaults.ProbeLimit, cancellationToken);
        if (list.Kind != NetworkCallKind.Ok && list.Kind != NetworkCallKind.Forbidden)
        {
            return FromFailure(list.Kind, list.RetryAfterSeconds);
        }

        var missing = new List<string>();
        if (identity.Kind == NetworkCallKind.Forbidden)
        {
            missing.Add(MastodonScopeRule.IdentityScope);
        }

        if (list.Kind == NetworkCallKind.Forbidden)
        {
            missing.Add(MastodonScopeRule.NotificationsScope);
        }

        if (missing.Count > 0)
        {
            return appProven ? MastodonTokenCheck.Missing(missing) : MastodonTokenCheck.Unavailable();
        }

        return identity.IsOk ? MastodonTokenCheck.Valid(identity.Value, scopesProven) : MastodonTokenCheck.Unavailable();
    }

    private static MastodonTokenCheck FromFailure(NetworkCallKind kind, int? retryAfterSeconds) => kind switch
    {
        NetworkCallKind.SignInRequired => MastodonTokenCheck.Refused(),
        NetworkCallKind.RateLimited => MastodonTokenCheck.Limited(retryAfterSeconds ?? MastodonApiConstants.DefaultRetryAfterSeconds),
        _ => MastodonTokenCheck.Unavailable(),
    };
}
