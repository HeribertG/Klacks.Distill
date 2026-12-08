// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Graph;

/// <summary>
/// Chooses which of several copies of one mail "In Outlook öffnen" opens: the copy in the Inbox; otherwise a copy that is not in
/// Deleted Items (a copy without a folder id counts as outside it); a copy in Deleted Items only when every copy lies there (it is
/// still the mail). Among the candidates of a step the oldest received wins (a copy without a time last, then Graph's order), so a
/// later duplicate with the same Message-ID, for example one an attacker sent, never wins by the order of Graph's answer. Without
/// the folder id needed for a step nothing is chosen, so the caller stays with "ambiguous" instead of guessing.
/// </summary>
internal static class GraphMailCopyChoice
{
    /// <param name="copies">The copies in the order of Graph's answer</param>
    /// <param name="inboxId">The id of the well-known folder Inbox, or null when it could not be read</param>
    internal static GraphMailCopy? InInbox(IReadOnlyList<GraphMailCopy> copies, string? inboxId) =>
        inboxId is null ? null : Oldest(copies.Where(copy => string.Equals(copy.ParentFolderId, inboxId, StringComparison.Ordinal)));

    /// <param name="copies">The copies in the order of Graph's answer</param>
    /// <param name="deletedItemsId">The id of the well-known folder Deleted Items, or null when it could not be read</param>
    internal static GraphMailCopy? OutsideDeletedItems(IReadOnlyList<GraphMailCopy> copies, string? deletedItemsId)
    {
        if (deletedItemsId is null)
        {
            return null;
        }

        return Oldest(copies.Where(copy => !string.Equals(copy.ParentFolderId, deletedItemsId, StringComparison.Ordinal)))
            ?? Oldest(copies);
    }

    private static GraphMailCopy? Oldest(IEnumerable<GraphMailCopy> copies) =>
        copies
            .OrderBy(copy => copy.ReceivedUtc is null)
            .ThenBy(copy => copy.ReceivedUtc)
            .FirstOrDefault();
}
