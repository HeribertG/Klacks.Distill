// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Starts one pass outside the request: it runs with the application's stopping token, so leaving the page does not cancel it.
/// </summary>
public interface IPipelineBackgroundStarter
{
    /// <summary>
    /// Takes the run gate and starts the pass; false, and nothing started, when a pass is already running.
    /// </summary>
    bool TryStart();
}
