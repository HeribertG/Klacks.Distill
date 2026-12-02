// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The typed result of one call of a web-source client: the kind, the parsed value when it is <see cref="NetworkCallKind.Ok"/>, the
/// seconds the server asked to wait when it is <see cref="NetworkCallKind.RateLimited"/>, whether an answer that was used reported no
/// calls left in the window (<see cref="LimitReached"/>: the caller makes no further request in that pass). A 403 is only
/// <see cref="NetworkCallKind.Forbidden"/>: whether it names a missing scope is never read from the answer. Carries no text of the
/// server's answer.
/// </summary>
public sealed record NetworkCallResult<T>(NetworkCallKind Kind, T? Value, int? RetryAfterSeconds, bool LimitReached)
{
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsOk => Kind == NetworkCallKind.Ok && Value is not null;

    public static NetworkCallResult<T> Ok(T value, bool limitReached = false) =>
        new(NetworkCallKind.Ok, value, null, limitReached);

    public static NetworkCallResult<T> Fail(NetworkCallKind kind, int? retryAfterSeconds = null) =>
        new(kind, default, retryAfterSeconds, false);
}
