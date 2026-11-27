// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the status store knows at one moment.
/// </summary>
/// <param name="RunningSinceUtc">Start of the pass that runs now; null when none runs</param>
/// <param name="LastPass">The last pass that ended; null until one has ended since the process started</param>
public sealed record PipelineStatusSnapshot(DateTime? RunningSinceUtc, PipelineLastPass? LastPass);
