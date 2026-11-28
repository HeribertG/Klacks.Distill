// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks how many notes are open, stepped back and done under the list filters.
/// </summary>
/// <param name="Selection">The list filters without state, order and page</param>
public sealed record CountNotesByStateQuery(NoteSelection Selection) : IRequest<NoteStateCounts>;
