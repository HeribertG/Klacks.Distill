// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Query of the notes list. Every filter is optional; <see cref="Sort"/> Importance orders by importance, then newest received. <see cref="Search"/> keeps only notes whose title, summary, expected action, sender, subject or mailbox name contains every word.
/// </summary>
public sealed class NoteListFilter
{
    [Range(DistillerDefaults.MinImportance, DistillerDefaults.MaxImportance)]
    public int? MinImportance { get; set; }

    [EnumDataType(typeof(NoteKind))]
    public NoteKind? Kind { get; set; }

    public Guid? AccountId { get; set; }

    public bool? HasDeadline { get; set; }

    [SearchText]
    public string? Search { get; set; }

    [EnumDataType(typeof(NoteSort))]
    public NoteSort Sort { get; set; } = NoteSort.Importance;

    [Range(ListPaging.FirstPage, ListPaging.MaxPage)]
    public int Page { get; set; } = ListPaging.FirstPage;

    [Range(ListPaging.MinPageSize, ListPaging.MaxPageSize)]
    public int PageSize { get; set; } = ListPaging.DefaultPageSize;
}
