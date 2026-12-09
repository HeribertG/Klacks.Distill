// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// What a turn of the assistant learned from the run of the setup playbook before the model is asked.
/// </summary>
/// <param name="Refused">True when the turn asked for setup help and no fallback was pending</param>
/// <param name="Brief">The brief of a setup-help turn, written by Distill; null for a normal turn</param>
public sealed record SetupHelpPreparation(bool Refused, string? Brief)
{
    public static SetupHelpPreparation NormalTurn { get; } = new(false, null);

    public static SetupHelpPreparation NothingPending { get; } = new(true, null);
}
