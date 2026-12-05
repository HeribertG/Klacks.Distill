// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Query of the sign-in log: the page number (from 1) and the number of rows per page.
/// </summary>
public sealed class SignInEventListFilter
{
    [Range(ListPaging.FirstPage, ListPaging.MaxPage)]
    public int Page { get; set; } = ListPaging.FirstPage;

    [Range(ListPaging.MinPageSize, ListPaging.MaxPageSize)]
    public int PageSize { get; set; } = ListPaging.DefaultPageSize;
}
