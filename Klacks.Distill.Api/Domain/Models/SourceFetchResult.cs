// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What one read of a source returned.
/// </summary>
/// <param name="UidValidity">Validity token of the source folder; a change invalidates every earlier UID</param>
/// <param name="Messages">Readable new messages, in UID order, up to the first unreadable one</param>
/// <param name="UnreadableUid">UID of the first message that could not be read in this pass, or null; nothing after it was fetched</param>
public sealed record SourceFetchResult(long UidValidity, IReadOnlyList<SourceMessage> Messages, long? UnreadableUid);
