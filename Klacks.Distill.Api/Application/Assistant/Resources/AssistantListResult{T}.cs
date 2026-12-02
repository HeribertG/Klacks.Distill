// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The result of a list skill: how many items it holds, how many items match in all, whether the list was cut, and the items.
/// </summary>
/// <typeparam name="T">The kind of item the list holds</typeparam>
/// <param name="Count">How many items the list holds</param>
/// <param name="Total">How many items match in all; never less than <paramref name="Count"/></param>
/// <param name="Truncated">True when more items match than the list holds</param>
/// <param name="Items">The items, at most twenty</param>
public sealed record AssistantListResult<T>(int Count, int Total, bool Truncated, IReadOnlyList<T> Items)
{
    public static AssistantListResult<T> Of(IReadOnlyList<T> items) => Of(items, items.Count);

    public static AssistantListResult<T> Of(IReadOnlyList<T> items, int total)
    {
        var all = Math.Max(total, items.Count);
        return new(items.Count, all, all > items.Count, items);
    }
}
