// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Limits and wire words of the assistant routes. <see cref="MaxBodyBytes"/>: the largest body of a turn request; the message itself
/// may hold 2000 characters (every one JSON-escaped as up to six bytes), so a bigger body is refused with 413 before it is read.
/// The event stream carries a hint for a reverse proxy not to buffer it.
/// </summary>

namespace Klacks.Distill.Api.Presentation.Constants;

public static class AssistantRequestLimits
{
    public const int MaxBodyBytes = 16 * 1024;

    public const string ProxyBufferingHeaderName = "X-Accel-Buffering";
    public const string ProxyBufferingOff = "no";
    public const string EventPrefix = "event: ";
    public const string DataPrefix = "data: ";
    public const string LineEnd = "\n";
}
