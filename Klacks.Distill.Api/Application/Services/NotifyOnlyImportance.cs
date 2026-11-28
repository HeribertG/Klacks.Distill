// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The importance of a note made without AI: a direct message, a mention or a reply to the owner's message 4 (addressed to him), a
/// group message, a thread reply (or anything else) 3.
/// </summary>
internal static class NotifyOnlyImportance
{
    internal static int For(ChatContext? context) => context is ChatContext.DirectMessage or ChatContext.Mention or ChatContext.Reply
        ? NotifyOnlyDefaults.AddressedImportance
        : NotifyOnlyDefaults.ConversationImportance;
}
