// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a 412: the scope names of the manifest the token lacks. Not secret; Distill's own names, not Slack's text.
/// </summary>
public sealed record SlackMissingScopes(IReadOnlyList<string> MissingScopes);
