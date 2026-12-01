// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The result of a list skill: how many items it holds and the items.
/// </summary>
/// <typeparam name="T">The kind of item the list holds</typeparam>
/// <param name="Count">How many items the list holds</param>
/// <param name="Items">The items, at most twenty</param>
public sealed record AssistantListResult<T>(int Count, IReadOnlyList<T> Items)
{
    public static AssistantListResult<T> Of(IReadOnlyList<T> items) => new(items.Count, items);
}
