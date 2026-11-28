// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Where the next page of the chat list starts: the date and id of the oldest top message of the previous page and its chat.
/// </summary>
public sealed record TelegramDialogOffset(DateTime DateUtc, int MessageId, TelegramPeer Peer);
