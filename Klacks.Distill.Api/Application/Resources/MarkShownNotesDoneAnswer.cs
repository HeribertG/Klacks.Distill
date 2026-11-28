// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The 200 answer of "mark all shown done".
/// </summary>
/// <param name="Marked">How many notes were marked done</param>
public sealed record MarkShownNotesDoneAnswer(int Marked);
