// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The outcome of "mark all shown done".
/// </summary>
/// <param name="Result">Marked, or the list changed (nothing was marked)</param>
/// <param name="Marked">How many notes were marked; 0 when the list changed</param>
public sealed record MarkShownNotesDoneOutcome(MarkShownNotesDoneResult Result, int Marked);
