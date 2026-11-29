// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Lets only one model update run at a time in this process.
/// </summary>
public interface ILlmModelSyncGate
{
    /// <summary>
    /// Returns a lease that holds the gate until it is disposed, or null when a model update is already running.
    /// </summary>
    IDisposable? TryEnter();
}
