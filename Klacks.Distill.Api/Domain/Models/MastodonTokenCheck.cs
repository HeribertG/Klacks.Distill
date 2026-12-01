// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The result of checking a Mastodon access token: valid (with the identity it belongs to), refused by the instance, lacking a scope
/// Distill needs (<see cref="MissingScopes"/>), registered with a scope that is not read-only (<see cref="WritableScopes"/>),
/// rate limited (with the seconds to wait) or the instance not usable. The scope names are Distill's own fixed vocabulary, never
/// text of the instance. Never holds the token. <see cref="ScopesProven"/> is true only for a valid token whose registered scopes
/// were all read from the instance and are all read-only; it is false when the instance omitted the scopes, answered 403 on the
/// application check, or sent a <c>scopes</c> member that is not a complete list of strings, and then the token is still accepted
/// (the allow-list of the client is the only guard) but the owner is told it could not be proven.
/// </summary>
public sealed record MastodonTokenCheck(
    MastodonTokenCheckKind Kind,
    MastodonIdentity? Identity,
    IReadOnlyList<string> MissingScopes,
    IReadOnlyList<string> WritableScopes,
    int? RetryAfterSeconds,
    bool ScopesProven = false)
{
    public static MastodonTokenCheck Valid(MastodonIdentity identity, bool scopesProven = false) =>
        new(MastodonTokenCheckKind.Valid, identity, [], [], null, scopesProven);

    public static MastodonTokenCheck Refused() => new(MastodonTokenCheckKind.Refused, null, [], [], null);

    public static MastodonTokenCheck Missing(IReadOnlyList<string> scopes) => new(MastodonTokenCheckKind.MissingScopes, null, scopes, [], null);

    public static MastodonTokenCheck Writable(IReadOnlyList<string> scopes) => new(MastodonTokenCheckKind.WritableToken, null, [], scopes, null);

    public static MastodonTokenCheck Limited(int retryAfterSeconds) => new(MastodonTokenCheckKind.RateLimited, null, [], [], retryAfterSeconds);

    public static MastodonTokenCheck Unavailable() => new(MastodonTokenCheckKind.Unavailable, null, [], [], null);
}
