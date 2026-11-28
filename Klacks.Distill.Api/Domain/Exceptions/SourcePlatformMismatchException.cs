// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Exceptions;

/// <summary>
/// A reader delivered a message whose platform does not belong to its account's kind (a Telegram account's reader said Slack, for
/// example). This is a programming error of the reader: the message is refused before anything is stored, and the account's pass ends
/// with this exception's name as its last error. The message carries the kinds only, no data from the message.
/// </summary>
/// <param name="kind">The account's source kind</param>
/// <param name="platform">The platform the reader claimed</param>
public sealed class SourcePlatformMismatchException(SourceKind kind, MessagePlatform platform)
    : Exception($"A reader of a {kind} account delivered a {platform} message")
{
    public SourceKind Kind { get; } = kind;

    public MessagePlatform Platform { get; } = platform;
}
