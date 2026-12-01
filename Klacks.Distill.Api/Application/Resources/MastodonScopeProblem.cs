// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a 412: the scope names the token lacks and the scope names its application is registered with beyond read access.
/// Not secret; Distill's own fixed names, never the instance's text.
/// </summary>
/// <param name="MissingScopes">Scopes Distill needs and the token does not have</param>
/// <param name="WritableScopes">Registered scopes that are not read-only; Distill refuses a token that has any</param>
public sealed record MastodonScopeProblem(IReadOnlyList<string> MissingScopes, IReadOnlyList<string> WritableScopes);
