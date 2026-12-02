// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// What one round of skill calls gave: a result entry per call, in the order the model made them; the entries of the calls within
/// the per-round limit (a name outside the catalogue as unknown_skill), which the round's call list names; and how many calls
/// succeeded (a refused name, a call over the limit, an invalid argument or a failed skill does not count).
/// </summary>
/// <param name="Entries">The result entries, one per call</param>
/// <param name="Listed">The entries of the calls within the per-round limit, in order</param>
/// <param name="SkillsSucceeded">How many calls reached their skill and succeeded</param>
internal sealed record AssistantRoundResult(IReadOnlyList<ToolResultEntry> Entries, IReadOnlyList<ToolResultEntry> Listed, int SkillsSucceeded);
