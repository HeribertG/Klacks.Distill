// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The raw outcome of one request through <see cref="BoundedJsonResponse"/>: the kind, the parsed JSON body when it is
/// <see cref="NetworkCallKind.Ok"/> (owned by the reply, disposed with it), the seconds the server asked to wait, whether the answer
/// reported no calls left, for a failure caused by an exception its type name only, never its message, and for a 403 the short
/// error type the body named (only when the client's options ask for it and the value has the shape of an error type).
/// </summary>
internal sealed class NetworkReply : IDisposable
{
    private NetworkReply(
        NetworkCallKind kind, JsonDocument? body, int? retryAfterSeconds, bool limitReached, string? exceptionType, string? errorType = null)
    {
        Kind = kind;
        Body = body;
        RetryAfterSeconds = retryAfterSeconds;
        LimitReached = limitReached;
        ExceptionType = exceptionType;
        ErrorType = errorType;
    }

    internal NetworkCallKind Kind { get; }

    internal JsonDocument? Body { get; }

    internal int? RetryAfterSeconds { get; }

    internal bool LimitReached { get; }

    internal string? ExceptionType { get; }

    internal string? ErrorType { get; }

    internal static NetworkReply Success(JsonDocument body, bool limitReached) =>
        new(NetworkCallKind.Ok, body, null, limitReached, null);

    internal static NetworkReply Failure(NetworkCallKind kind, string? exceptionType = null, int? retryAfterSeconds = null) =>
        new(kind, null, retryAfterSeconds, false, exceptionType);

    internal static NetworkReply Forbidden(string? errorType) =>
        new(NetworkCallKind.Forbidden, null, null, false, null, errorType);

    public void Dispose() => Body?.Dispose();
}
