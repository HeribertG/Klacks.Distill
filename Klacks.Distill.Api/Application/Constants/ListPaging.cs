// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Paging bounds of every list endpoint. <see cref="MaxPage"/> keeps the offset far below the integer range.
/// </summary>
public static class ListPaging
{
    public const int FirstPage = 1;
    public const int MaxPage = 100_000;
    public const int MinPageSize = 1;
    public const int MaxPageSize = 100;
    public const int DefaultPageSize = 50;
}
