// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One message as a reader returned it; the body exists only in memory. A mail has a UID and no chat context. A chat message has
/// UID 0, its <see cref="ChatContext"/>, the parent timestamp <see cref="ThreadTs"/> when it sits in a thread (for the open link), and, only when its source may use AI, up to three earlier messages of the conversation in
/// <see cref="Context"/>; for a source without AI the reader gives at most the preview as <see cref="BodyText"/> and no context.
/// <see cref="ContentLabel"/> is the label key (<c>preview.*</c>) of a chat message without text, in every mode, for a template note
/// of a message that may not reach a model; it never goes into a prompt.
/// </summary>
public sealed record SourceMessage(
    long Uid,
    string ExternalId,
    string SenderName,
    string SenderAddress,
    string Subject,
    DateTime ReceivedUtc,
    string BodyText,
    bool IsBulk,
    MessagePlatform Platform,
    ChatContext? ChatContext = null,
    IReadOnlyList<ChatContextLine>? Context = null,
    string? ThreadTs = null,
    string? ContentLabel = null);
