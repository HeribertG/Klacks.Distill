// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

public sealed record ProviderSyncSummary(
    string ProviderId,
    int NewModelsCount,
    int FailedModelsCount,
    int DeactivatedModelsCount,
    ProviderSyncSkip? Skipped,
    bool ListIncomplete = false);
