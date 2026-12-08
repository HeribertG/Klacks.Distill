// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// How many notes are in each state under the list filters, all read from one snapshot and limited to the notes created on the server
/// up to <paramref name="ListedAtUtc"/>, with a digest of exactly the notes "mark all shown done" would mark in each of the two state
/// filters it accepts. Each count is the total of the list with that state filter, so <paramref name="SteppedBack"/> is a part of
/// <paramref name="Done"/>.
/// </summary>
/// <param name="Open">Open notes</param>
/// <param name="SteppedBack">Notes Distill took out of Open itself: read or moved in their source and not held, or deleted there (the filter "read, moved or deleted")</param>
/// <param name="Done">The Done tab: notes the owner marked done, together with the stepped-back notes</param>
/// <param name="ListedAtUtc">The list time (UTC, whole milliseconds), taken before the snapshot; "mark all shown done" sends it back</param>
/// <param name="OpenDigest">Digest of the ids of the counted Open notes (32 lowercase hex digits); sent back with a bulk on Open</param>
/// <param name="SteppedBackDigest">Digest of the ids of the counted stepped-back notes; sent back with a bulk on SteppedBack</param>
public sealed record NoteStateCounts(
    int Open, int SteppedBack, int Done, DateTime ListedAtUtc, string OpenDigest, string SteppedBackDigest);
