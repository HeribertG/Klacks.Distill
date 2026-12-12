// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// One step of the alignment of the recognised tokens with the cleaned tokens.
/// </summary>
/// <param name="Operation">A pair of equal tokens, a recognised token that was dropped, or a cleaned token that was added</param>
/// <param name="Recognised">The index of the recognised token; -1 for an added token</param>
/// <param name="Cleaned">The index of the cleaned token; -1 for a dropped token</param>
public readonly record struct CleanupAlignmentStep(CleanupAlignmentOperation Operation, int Recognised, int Cleaned);
