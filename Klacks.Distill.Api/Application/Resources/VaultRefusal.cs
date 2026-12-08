// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a refused vault request: the name of the result and nothing else. The extension reads exactly this word.
/// </summary>
/// <param name="Result">Why the route refused, for example <c>VersionConflict</c></param>
public sealed record VaultRefusal(string Result);
