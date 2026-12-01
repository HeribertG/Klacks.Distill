// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// One stretch of a text that becomes a token: a pattern value (kind set, entry null) or a name (entry and part number set). It holds
/// no text; the forward pass cuts the exact spelling out of the text when it numbers the token.
/// </summary>
/// <param name="Index">Start of the stretch</param>
/// <param name="Length">Length of the stretch</param>
/// <param name="Kind">The kind of a pattern value, null for a name</param>
/// <param name="Entry">The name entry, null for a pattern value</param>
/// <param name="PartNumber">0 for a whole name, else the number of the word</param>
internal readonly record struct PseudonymReplacement(int Index, int Length, PseudonymKind? Kind, PseudonymEntry? Entry, int PartNumber);
