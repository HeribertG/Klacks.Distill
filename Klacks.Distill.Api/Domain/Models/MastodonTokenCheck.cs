// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The result of checking a Mastodon access token: valid (with the identity it belongs to), refused by the instance, lacking a scope
/// Distill needs (<see cref="MissingScopes"/>), registered with a scope that is not read-only (<see cref="WritableScopes"/>),
/// rate limited (with the seconds to wait) or the instance not usable. The scope names are Distill's own fixed vocabulary, never
/// text of the instance. Never holds the token.
/// </summary>
public sealed record MastodonTokenCheck(
    MastodonTokenCheckKind Kind,
    MastodonIdentity? Identity,
    IReadOnlyList<string> MissingScopes,
    IReadOnlyList<string> WritableScopes,
    int? RetryAfterSeconds)
{
    public static MastodonTokenCheck Valid(MastodonIdentity identity) => new(MastodonTokenCheckKind.Valid, identity, [], [], null);

    public static MastodonTokenCheck Refused() => new(MastodonTokenCheckKind.Refused, null, [], [], null);

    public static MastodonTokenCheck Missing(IReadOnlyList<string> scopes) => new(MastodonTokenCheckKind.MissingScopes, null, scopes, [], null);

    public static MastodonTokenCheck Writable(IReadOnlyList<string> scopes) => new(MastodonTokenCheckKind.WritableToken, null, [], scopes, null);

    public static MastodonTokenCheck Limited(int retryAfterSeconds) => new(MastodonTokenCheckKind.RateLimited, null, [], [], retryAfterSeconds);

    public static MastodonTokenCheck Unavailable() => new(MastodonTokenCheckKind.Unavailable, null, [], [], null);
}
