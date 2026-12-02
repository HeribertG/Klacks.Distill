// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// What one round of skill calls gave: a result entry per call, in the order the model made them, and how many skills actually ran
/// (a refused name or a call over the per-round limit does not count).
/// </summary>
/// <param name="Entries">The result entries, one per call</param>
/// <param name="SkillsRun">How many calls reached their skill</param>
internal sealed record AssistantRoundResult(IReadOnlyList<ToolResultEntry> Entries, int SkillsRun);
