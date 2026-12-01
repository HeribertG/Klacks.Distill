// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// How the last pass of the pipeline ended: when it began and ended and its outcome. Its counters are not part of it: they count
/// messages that never reach a model.
/// </summary>
/// <param name="StartedUtc">When the pass began</param>
/// <param name="FinishedUtc">When the pass ended</param>
/// <param name="Outcome">Completed, failed or cancelled</param>
public sealed record AssistantLastPassItem(DateTime StartedUtc, DateTime FinishedUtc, PipelinePassOutcome Outcome);
