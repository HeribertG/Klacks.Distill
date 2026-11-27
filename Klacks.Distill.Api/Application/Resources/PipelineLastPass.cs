// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The last pass that ended, with how it ended.
/// </summary>
/// <param name="StartedUtc">When the pass began</param>
/// <param name="FinishedUtc">When the pass ended</param>
/// <param name="Outcome">Completed, failed or cancelled</param>
/// <param name="Counters">The counters of a completed pass; null when it failed or was cancelled</param>
public sealed record PipelineLastPass(DateTime StartedUtc, DateTime FinishedUtc, PipelinePassOutcome Outcome, PipelineRunResult? Counters);
