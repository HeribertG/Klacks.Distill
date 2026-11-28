// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A message Distill has seen: header data only, never the body. A chat message has a <see cref="ChatContext"/> and an external id
/// built by <see cref="Services.ChatMessageId"/>. Invariant: a reference with <see cref="ExcludedFromAi"/> set, its note, its sender
/// name and its conversation label never reach the distiller, the bulk checker, an embedding model, the command loop, the MCP
/// server or any model-written digest. The flag is set at capture from the account's effective mode and never cleared.
/// <see cref="SenderIsBot"/> says that a bot or an app sent the chat message (its name is chosen by the app and proves nothing about
/// who wrote it); false for mail and for every reference stored before the flag existed. <see cref="FailureReason"/> says why a
/// failed reference failed (<see cref="MessageFailureReason.Other"/> unless it was skipped after failed passes).
/// <see cref="InternetMessageId"/> is the mail's Message-ID in the form of <see cref="Services.InternetMessageIdRule"/>, null for
/// chat messages, for mails without a usable header, for mails captured before stage 1h, for references that ended without a note
/// (<see cref="Services.MessageIdRetention"/>) and for bare references (<see cref="ProcessingState.Expired"/>); it is used only to
/// build an open link and is never logged.
/// </summary>
public class MessageRef
{
    public Guid Id { get; set; }

    public Guid SourceAccountId { get; set; }

    [MaxLength(FieldLimits.ExternalIdLength)]
    public string ExternalId { get; set; } = string.Empty;

    public MessagePlatform Platform { get; set; }

    [MaxLength(FieldLimits.NameLength)]
    public string SenderName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.HostLength)]
    public string SenderAddress { get; set; } = string.Empty;

    [MaxLength(FieldLimits.SubjectLength)]
    public string Subject { get; set; } = string.Empty;

    public DateTime ReceivedUtc { get; set; }

    public ProcessingState State { get; set; }

    public int Attempts { get; set; }

    public MessageFailureReason FailureReason { get; set; }

    public bool BulkPreChecked { get; set; }

    public int BulkCheckTries { get; set; }

    public bool BulkPromoted { get; set; }

    public DateTime CreatedUtc { get; set; }

    public ChatContext? ChatContext { get; set; }

    public bool ExcludedFromAi { get; set; }

    [MaxLength(FieldLimits.ChatIdLength)]
    public string? ChatThreadTs { get; set; }

    public bool SenderIsBot { get; set; }

    [MaxLength(FieldLimits.InternetMessageIdLength)]
    public string? InternetMessageId { get; set; }
}