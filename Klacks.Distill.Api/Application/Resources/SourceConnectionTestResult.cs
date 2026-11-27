// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Result of a mailbox connection test.
/// </summary>
/// <param name="Ok">True when the connection, the login and opening the folder worked</param>
/// <param name="Kind">The result kind</param>
/// <param name="MessageCount">Number of messages in the folder, only when a mailbox is connected; null for Slack</param>
public sealed record SourceConnectionTestResult(bool Ok, SourceConnectionTestKind Kind, int? MessageCount)
{
    public static SourceConnectionTestResult Connected(int messageCount) =>
        new(true, SourceConnectionTestKind.Connected, messageCount);

    public static SourceConnectionTestResult ConnectedWithoutCount() => new(true, SourceConnectionTestKind.Connected, null);

    public static SourceConnectionTestResult Failure(SourceConnectionTestKind kind) => new(false, kind, null);
}
