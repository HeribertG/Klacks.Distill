// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// What the model update changed at one provider, and why it stopped early.
/// </summary>
internal sealed class ProviderSyncChanges
{
    internal List<string> NewNames { get; } = [];

    internal List<string> FailedNames { get; } = [];

    internal List<string> DeactivatedNames { get; } = [];

    internal List<LlmModelSyncTestResult> TestResults { get; } = [];

    internal List<LlmModelSetting> EnabledModels { get; } = [];

    internal ProviderSyncSkip? Skipped { get; set; }

    internal bool ListIncomplete { get; set; }

    internal bool ListRead { get; set; }

    internal bool HasChanges => NewNames.Count > 0 || FailedNames.Count > 0 || DeactivatedNames.Count > 0;

    internal void AddResult(string apiModelId, string modelName, ModelProbeResult probe) =>
        TestResults.Add(new LlmModelSyncTestResult
        {
            ApiModelId = apiModelId,
            ModelName = modelName,
            Passed = probe.Passed,
            ErrorKind = probe.Passed ? null : probe.ErrorKind,
            DurationMs = probe.DurationMs,
        });

    internal LlmModelSyncLog ToLog(LlmProviderSetting provider, DateTime syncedAt) => new()
    {
        Id = Guid.NewGuid(),
        ProviderId = provider.ProviderId,
        ProviderName = provider.ProviderName,
        SyncedUtc = syncedAt,
        NewModelsCount = NewNames.Count,
        FailedModelsCount = FailedNames.Count,
        DeactivatedModelsCount = DeactivatedNames.Count,
        NewModelNames = NewNames,
        FailedModelNames = FailedNames,
        DeactivatedModelNames = DeactivatedNames,
        ModelTestResults = TestResults,
    };
}
