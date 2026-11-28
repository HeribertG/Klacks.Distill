// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Values of <c>ModelGateCause</c> in the counters of a pass: why no model call was made for a part of that pass although a usable
/// model was configured. <see cref="UsageNotRecordable"/>: the token usage could not be stored
/// <see cref="PipelineDefaults.FailedUsageWritesBeforeModelGateCloses"/> times in a row in this process, so the pass made no further
/// model call (the messages wait as pending, exactly as when the provider is down) until a usage write succeeds again. A pass without a
/// closed gate, and a gate closed only because the provider is down, report no cause.
/// </summary>
public static class ModelGateCauses
{
    public const string UsageNotRecordable = "UsageNotRecordable";
}
