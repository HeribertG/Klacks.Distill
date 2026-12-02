// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The typed result of one call of a web-source client: the kind, the parsed value when it is <see cref="NetworkCallKind.Ok"/>, the
/// seconds the server asked to wait when it is <see cref="NetworkCallKind.RateLimited"/>, whether an answer that was used reported no
/// calls left in the window (<see cref="LimitReached"/>: the caller makes no further request in that pass). A 403 is
/// <see cref="NetworkCallKind.Forbidden"/>; only a client whose options name a forbidden error-type property gets the checked short
/// error type of the body in <see cref="ErrorType"/> (Mastodon and Hacker News never do). Carries no other text of the server's answer.
/// </summary>
public sealed record NetworkCallResult<T>(
    NetworkCallKind Kind, T? Value, int? RetryAfterSeconds, bool LimitReached, string? ErrorType = null)
{
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsOk => Kind == NetworkCallKind.Ok && Value is not null;

    public static NetworkCallResult<T> Ok(T value, bool limitReached = false) =>
        new(NetworkCallKind.Ok, value, null, limitReached);

    public static NetworkCallResult<T> Fail(NetworkCallKind kind, int? retryAfterSeconds = null, string? errorType = null) =>
        new(kind, default, retryAfterSeconds, false, errorType);
}
