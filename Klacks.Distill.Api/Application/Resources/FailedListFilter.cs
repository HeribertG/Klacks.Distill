// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Validation;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Query of the failed list: the optional search text, the page number (from 1) and the number of entries per page.
/// </summary>
public sealed class FailedListFilter
{
    [SearchText]
    public string? Search { get; set; }

    [Range(ListPaging.FirstPage, ListPaging.MaxPage)]
    public int Page { get; set; } = ListPaging.FirstPage;

    [Range(ListPaging.MinPageSize, ListPaging.MaxPageSize)]
    public int PageSize { get; set; } = ListPaging.DefaultPageSize;
}
