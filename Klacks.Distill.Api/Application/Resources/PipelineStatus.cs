// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The pipeline status for the UI.
/// </summary>
/// <param name="Running">True exactly while a start would be refused, whoever holds the run gate</param>
/// <param name="RunningSinceUtc">Start of the pass that runs now; can be null for a moment while <paramref name="Running"/> is true</param>
/// <param name="LastPass">The last pass that ended; null until one has ended since the process started</param>
/// <param name="PollingEnabled">Whether the timer starts passes</param>
/// <param name="PollIntervalMinutes">Effective minutes between two timer passes</param>
public sealed record PipelineStatus(bool Running, DateTime? RunningSinceUtc, PipelineLastPass? LastPass, bool PollingEnabled, int PollIntervalMinutes);
