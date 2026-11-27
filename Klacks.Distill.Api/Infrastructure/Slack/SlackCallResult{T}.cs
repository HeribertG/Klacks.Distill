// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// The typed result of one Slack call: the kind, the parsed value when it is <see cref="SlackCallKind.Ok"/>, and the seconds Slack
/// asked to wait when it is <see cref="SlackCallKind.RateLimited"/>. Carries no text of Slack's answer.
/// </summary>
public sealed record SlackCallResult<T>(SlackCallKind Kind, T? Value, int? RetryAfterSeconds)
{
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsOk => Kind == SlackCallKind.Ok && Value is not null;

    public static SlackCallResult<T> Ok(T value) => new(SlackCallKind.Ok, value, null);

    public static SlackCallResult<T> Fail(SlackCallKind kind, int? retryAfterSeconds = null) => new(kind, default, retryAfterSeconds);
}
