// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// How many notes are in each state under the list filters, all read from one snapshot and limited to the notes created on the server
/// up to <paramref name="ListedAtUtc"/>, with a digest of exactly the notes "mark all shown done" would mark in each of the two tabs it
/// accepts.
/// </summary>
/// <param name="Open">Open notes</param>
/// <param name="SteppedBack">Notes read or gone in their source and not held</param>
/// <param name="Done">Notes the owner marked done</param>
/// <param name="ListedAtUtc">The list time (UTC, whole milliseconds), taken before the snapshot; "mark all shown done" sends it back</param>
/// <param name="OpenDigest">Digest of the ids of the counted Open notes (32 lowercase hex digits); sent back with a bulk on Open</param>
/// <param name="SteppedBackDigest">Digest of the ids of the counted stepped-back notes; sent back with a bulk on SteppedBack</param>
public sealed record NoteStateCounts(
    int Open, int SteppedBack, int Done, DateTime ListedAtUtc, string OpenDigest, string SteppedBackDigest);
