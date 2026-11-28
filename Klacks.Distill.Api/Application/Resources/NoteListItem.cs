// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

public sealed record NoteListItem(
    Guid MessageRefId,
    Guid SourceAccountId,
    string SourceAccountName,
    MessagePlatform Platform,
    string SenderName,
    string SenderAddress,
    string Subject,
    DateTime ReceivedUtc,
    string Topic,
    string Gist,
    string? ExpectedAction,
    DateOnly? Deadline,
    int Importance,
    NoteKind Kind,
    string Reason,
    NoteGistKind GistKind,
    ChatContext? ChatContext = null,
    bool WithoutAi = false,
    string? OpenUrl = null,
    bool SenderIsBot = false,
    NoteState State = NoteState.Open,
    NoteStateReason? StateReason = null,
    DateTime? DoneUtc = null,
    DateTime? KeptOpenUtc = null,
    SourceReadState SourceReadState = SourceReadState.Unknown,
    DateTime? SourceReadUtc = null,
    NoteOpenLinkKind? OpenLinkKind = null,
    NoteOpenVia? OpenVia = null);