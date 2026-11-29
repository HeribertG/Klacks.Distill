// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Query of the model update log.
/// </summary>
/// <param name="Limit">How many rows, newest first</param>
public sealed class LlmModelSyncLogQueryInput
{
    [Range(LlmModelSyncLimits.MinLogLimit, LlmModelSyncLimits.MaxLogLimit)]
    public int Limit { get; set; } = LlmModelSyncLimits.DefaultLogLimit;
}
