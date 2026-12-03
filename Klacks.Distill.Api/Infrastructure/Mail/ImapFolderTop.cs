// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using MailKit;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// The highest UID an opened folder can hold: its next UID less one, 0 for a folder whose next UID is 1. Without a valid next UID
/// (the server did not send one) there is no top.
/// </summary>
internal static class ImapFolderTop
{
    /// <param name="uidNext">The folder's next UID as reported when it was opened, or null</param>
    internal static long? Of(UniqueId? uidNext) =>
        uidNext is { IsValid: true } next ? (long)next.Id - 1 : null;
}
