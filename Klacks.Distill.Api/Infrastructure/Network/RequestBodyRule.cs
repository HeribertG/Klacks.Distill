// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The JSON body a POST route must carry: an object whose every property is named in <see cref="Properties"/>, appears once and passes
/// its predicate, and which holds every key of <see cref="Required"/>. <see cref="Empty"/> is the rule of a POST without any content.
/// </summary>
/// <param name="Properties">Each allowed property with the predicate its value must pass</param>
/// <param name="Required">The properties every request must carry; a subset of the keys of <paramref name="Properties"/></param>
public sealed record RequestBodyRule(IReadOnlyDictionary<string, Func<JsonElement, bool>> Properties, IReadOnlySet<string> Required)
{
    public const int MaxAllowedBodyBytes = 4096;

    public static RequestBodyRule Empty { get; } =
        new(new Dictionary<string, Func<JsonElement, bool>>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));

    public bool IsEmpty => ReferenceEquals(this, Empty);
}
