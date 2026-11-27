// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Records a pass that failed before it began, for example because the pipeline could not be created from the configuration (a wrong
/// time zone). The status then shows a failed pass instead of nothing. It must be called only by the holder of the run gate, and only
/// when the pipeline's own status recording did not start, so a failure is never recorded twice.
/// </summary>
public interface IPipelineStartFailureRecorder
{
    void RecordFailure();
}
