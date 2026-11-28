// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// How many notes are in each state under the list filters, all read from one snapshot and limited to the notes created on the server
/// up to <paramref name="ListedAtUtc"/>.
/// </summary>
/// <param name="Open">Open notes</param>
/// <param name="SteppedBack">Notes read or gone in their source and not held</param>
/// <param name="Done">Notes the owner marked done</param>
/// <param name="ListedAtUtc">The list time (UTC, whole milliseconds), taken before the snapshot; "mark all shown done" sends it back</param>
public sealed record NoteStateCounts(int Open, int SteppedBack, int Done, DateTime ListedAtUtc);
