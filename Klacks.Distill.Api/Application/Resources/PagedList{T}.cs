// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One page of a list. <paramref name="TotalCount"/> counts every entry that matches the filter, not only this page.
/// </summary>
/// <param name="Items">The entries of this page</param>
/// <param name="TotalCount">Number of all entries that match the filter</param>
/// <param name="Page">The page number, counted from 1</param>
/// <param name="PageSize">The requested number of entries per page</param>
public sealed record PagedList<T>(List<T> Items, int TotalCount, int Page, int PageSize);
