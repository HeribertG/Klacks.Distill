// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The Message-ID of a mail is kept only while a note can still follow, because it is used for nothing but the open link of a note.
/// A reference that ended without a note forgets it: a failed one (attempts used up, skipped after failed passes, refused as excluded
/// from AI), and a bulk one that is checked and not promoted (judged not relevant, recheck given up, or gone from the mailbox). An
/// unchecked or promoted bulk reference keeps it, because a recheck can still make it a note.
/// </summary>
public static class MessageIdRetention
{
    /// <param name="messageRef">The reference whose state was just decided; changed in place, saved by the caller</param>
    public static void ForgetWhenNoNoteCanFollow(MessageRef messageRef)
    {
        if (messageRef.State == ProcessingState.Failed
            || (messageRef.State == ProcessingState.Bulk && messageRef.BulkPreChecked && !messageRef.BulkPromoted))
        {
            messageRef.InternetMessageId = null;
        }
    }
}
