// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Marks done every note of a tab under the list filters that was created up to the list time, but only when exactly the notes the
/// UI showed match now: <paramref name="ShownCount"/> of them, with the digest <paramref name="ShownDigest"/>.
/// </summary>
/// <param name="Selection">The list filters as shown</param>
/// <param name="State">The tab: Open or SteppedBack</param>
/// <param name="ShownCount">The number of notes the UI showed for that tab</param>
/// <param name="ShownDigest">The digest of that tab from the same counts answer</param>
/// <param name="ListedAtUtc">The list time of the counts the UI showed (UTC); later notes are never marked</param>
public sealed record MarkShownNotesDoneCommand(
    NoteSelection Selection, NoteStateFilter State, int ShownCount, string ShownDigest, DateTime ListedAtUtc)
    : IRequest<MarkShownNotesDoneOutcome>;
