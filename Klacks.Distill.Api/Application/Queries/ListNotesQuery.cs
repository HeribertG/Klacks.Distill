// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for one page of notes, filtered and ordered by the filter.
/// </summary>
/// <param name="Filter">Filters, sort order and page</param>
public sealed record ListNotesQuery(NoteListFilter Filter) : IRequest<PagedList<NoteListItem>>;
