// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The result of get_pipeline_status: whether a pass runs, since when, whether the timer starts passes and how often, how the last
/// pass ended (null until one has ended since the process started) and the note counts the assistant may see.
/// </summary>
/// <param name="Running">True while a pass runs</param>
/// <param name="RunningSinceUtc">Start of the pass that runs now, or null</param>
/// <param name="PollingEnabled">Whether the timer starts passes</param>
/// <param name="PollIntervalMinutes">Minutes between two timer passes</param>
/// <param name="LastPass">How the last pass ended, or null</param>
/// <param name="NoteCounts">Notes per state, without notes excluded from AI</param>
public sealed record AssistantPipelineStatusResult(
    bool Running,
    DateTime? RunningSinceUtc,
    bool PollingEnabled,
    int PollIntervalMinutes,
    AssistantLastPassItem? LastPass,
    AssistantNoteCounts NoteCounts);
