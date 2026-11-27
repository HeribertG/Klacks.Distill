// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Process-wide record of the running pass and the last finished one. In memory: after a restart the last pass is unknown until
/// the next pass ends.
/// </summary>
public interface IPipelineStatusStore
{
    void Begin(DateTime startedUtc);

    void End(PipelineLastPass pass);

    PipelineStatusSnapshot Snapshot();
}
