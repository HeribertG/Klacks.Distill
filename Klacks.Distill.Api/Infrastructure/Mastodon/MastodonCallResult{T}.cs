// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// The typed result of one Mastodon call: the kind, the parsed value when it is <see cref="MastodonCallKind.Ok"/>, the seconds the
/// instance asked to wait when it is <see cref="MastodonCallKind.RateLimited"/>, whether an answer that was used reported no calls
/// left in the window (<see cref="LimitReached"/>: the caller makes no further request in that pass) and whether a 403 named
/// <c>insufficient_scope</c> (<see cref="InsufficientScope"/>). Carries no text of the instance's answer.
/// </summary>
public sealed record MastodonCallResult<T>(MastodonCallKind Kind, T? Value, int? RetryAfterSeconds, bool LimitReached, bool InsufficientScope)
{
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsOk => Kind == MastodonCallKind.Ok && Value is not null;

    public static MastodonCallResult<T> Ok(T value, bool limitReached = false) =>
        new(MastodonCallKind.Ok, value, null, limitReached, false);

    public static MastodonCallResult<T> Fail(MastodonCallKind kind, int? retryAfterSeconds = null, bool insufficientScope = false) =>
        new(kind, default, retryAfterSeconds, false, insufficientScope);
}
