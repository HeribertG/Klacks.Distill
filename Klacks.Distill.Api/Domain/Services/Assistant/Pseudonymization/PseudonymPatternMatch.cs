// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// A value found by pattern and where it stands in the text. It holds no text itself: the caller cuts the exact spelling out of the
/// text, so the pseudonym restores to the same spelling and a match never prints a value.
/// </summary>
/// <param name="Kind">What the value is</param>
/// <param name="Index">Start of the value in the text</param>
/// <param name="Length">Length of the value in the text</param>
public readonly record struct PseudonymPatternMatch(PseudonymKind Kind, int Index, int Length);
