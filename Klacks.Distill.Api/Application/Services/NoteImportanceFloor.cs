// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one place that keeps a request or a reply from being filed as noise (at least 3), and a chat direct message, mention or reply
/// to the owner's message from being noise (at least 2: it is addressed to the recipient by definition). Mail has no chat context and keeps the first rule only.
/// </summary>
internal static class NoteImportanceFloor
{
    internal static int Apply(NoteKind kind, int importance, ChatContext? chatContext = null)
    {
        var floored = kind is NoteKind.Request or NoteKind.Reply
            ? Math.Max(importance, DistillerDefaults.MinImportanceOfRequestOrReply)
            : importance;
        return chatContext is ChatContext.DirectMessage or ChatContext.Mention or ChatContext.Reply
            ? Math.Max(floored, DistillerDefaults.MinImportanceOfAddressedChat)
            : floored;
    }
}
