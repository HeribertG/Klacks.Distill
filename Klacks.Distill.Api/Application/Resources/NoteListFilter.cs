// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Query of the notes list: the shared filters of <see cref="NoteSelection"/>, the state tab (<see cref="State"/>, Open by
/// default), the order (<see cref="Sort"/> Importance: importance, then newest received) and the page. With <see cref="Focus"/>
/// (a message reference id) the list answers the page that holds that note under the same filters, tab and order instead of
/// <see cref="Page"/>; when the note is not in that list, the page asked for is answered.
/// </summary>
public sealed class NoteListFilter : NoteSelection
{
    [EnumDataType(typeof(NoteStateFilter))]
    public NoteStateFilter State { get; set; } = NoteStateFilter.Open;

    [EnumDataType(typeof(NoteSort))]
    public NoteSort Sort { get; set; } = NoteSort.Importance;

    [Range(ListPaging.FirstPage, ListPaging.MaxPage)]
    public int Page { get; set; } = ListPaging.FirstPage;

    [Range(ListPaging.MinPageSize, ListPaging.MaxPageSize)]
    public int PageSize { get; set; } = ListPaging.DefaultPageSize;

    public Guid? Focus { get; set; }
}
