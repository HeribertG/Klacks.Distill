// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// The size and the digest of one set of notes, both read by one statement from one snapshot.
/// </summary>
/// <param name="Count">How many notes the set holds</param>
/// <param name="Digest">The lowercase hex MD5 of the note ids in uuid order, joined by commas; the MD5 of the empty text for none</param>
internal sealed record NoteSetSummary(int Count, string Digest);
