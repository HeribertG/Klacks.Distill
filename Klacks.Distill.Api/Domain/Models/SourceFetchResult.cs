// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What one read of a source returned.
/// </summary>
/// <param name="UidValidity">Validity token of the source folder; a change invalidates every earlier UID</param>
/// <param name="Messages">Readable new messages, in UID order, up to the first unreadable one</param>
/// <param name="UnreadableUid">UID of the first message that could not be read in this pass, or null; nothing after it was fetched</param>
/// <param name="FolderTopUid">The highest UID the folder could hold when it was opened (its next UID less one; 0 for a folder that
/// never held a message), taken before the search, or null when the server did not tell. A pass that read nothing and has no stored
/// position under this UID validity stores it as the position, so later passes read by UID instead of by date</param>
/// <param name="CheckedReadStates">Per UID of a checked stored note its read state in the folder (read, unread, gone or deleted), or null
/// when no read state was asked; empty when the flags could not be read. A UID without an entry is left as it is</param>
/// <param name="CheckedAnswered">Per UID of a checked stored note still in the folder whether the owner answered it there (IMAP
/// <c>\Answered</c>), or null when no read state was asked. A UID without an entry (gone, or no flags) keeps what is stored</param>
public sealed record SourceFetchResult(
    long UidValidity,
    IReadOnlyList<SourceMessage> Messages,
    long? UnreadableUid,
    long? FolderTopUid = null,
    IReadOnlyDictionary<long, SourceReadState>? CheckedReadStates = null,
    IReadOnlyDictionary<long, bool>? CheckedAnswered = null);
