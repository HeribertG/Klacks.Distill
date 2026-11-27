// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Validation;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Query of the bulk list. <see cref="WaitingOnly"/> keeps only messages judged worth a look that still wait to become a note
/// (promoted and not checked). <see cref="Search"/> keeps only messages whose sender, subject or mailbox name contains every word.
/// </summary>
public sealed class BulkListFilter
{
    public bool WaitingOnly { get; set; }

    [SearchText]
    public string? Search { get; set; }

    [Range(ListPaging.FirstPage, ListPaging.MaxPage)]
    public int Page { get; set; } = ListPaging.FirstPage;

    [Range(ListPaging.MinPageSize, ListPaging.MaxPageSize)]
    public int PageSize { get; set; } = ListPaging.DefaultPageSize;
}
