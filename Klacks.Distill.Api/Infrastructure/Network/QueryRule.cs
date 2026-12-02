// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// The query a route may carry: each allowed key with the predicate its (unescaped) value must pass, and the keys that must be
/// present. A key outside <see cref="Values"/>, a repeated key, a key without a value or a missing required key refuses the request.
/// </summary>
/// <param name="Values">Each allowed key with its value predicate</param>
/// <param name="Required">The keys every request of the route must carry; a subset of the keys of <paramref name="Values"/></param>
public sealed record QueryRule(IReadOnlyDictionary<string, Func<string, bool>> Values, IReadOnlySet<string> Required);
