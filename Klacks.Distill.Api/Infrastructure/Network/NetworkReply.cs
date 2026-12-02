// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The raw outcome of one request through <see cref="BoundedJsonResponse"/>: the kind, the parsed JSON body when it is
/// <see cref="NetworkCallKind.Ok"/> (owned by the reply, disposed with it), the seconds the server asked to wait, whether the answer
/// reported no calls left, and for a failure caused by an exception its type name only, never its message.
/// </summary>
internal sealed class NetworkReply : IDisposable
{
    private NetworkReply(NetworkCallKind kind, JsonDocument? body, int? retryAfterSeconds, bool limitReached, string? exceptionType)
    {
        Kind = kind;
        Body = body;
        RetryAfterSeconds = retryAfterSeconds;
        LimitReached = limitReached;
        ExceptionType = exceptionType;
    }

    internal NetworkCallKind Kind { get; }

    internal JsonDocument? Body { get; }

    internal int? RetryAfterSeconds { get; }

    internal bool LimitReached { get; }

    internal string? ExceptionType { get; }

    internal static NetworkReply Success(JsonDocument body, bool limitReached) =>
        new(NetworkCallKind.Ok, body, null, limitReached, null);

    internal static NetworkReply Failure(NetworkCallKind kind, string? exceptionType = null, int? retryAfterSeconds = null) =>
        new(kind, null, retryAfterSeconds, false, exceptionType);

    public void Dispose() => Body?.Dispose();
}
