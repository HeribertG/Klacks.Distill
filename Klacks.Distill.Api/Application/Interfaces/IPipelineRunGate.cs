// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Lets only one pipeline pass run at a time, whether the polling timer or a manual request starts it.
/// </summary>
public interface IPipelineRunGate
{
    /// <summary>
    /// Returns a lease that holds the gate until it is disposed, or null when a pass is already running.
    /// </summary>
    IDisposable? TryEnter();

    /// <summary>
    /// True while a lease is held, so a new pass would be refused.
    /// </summary>
    bool IsRunning { get; }
}
