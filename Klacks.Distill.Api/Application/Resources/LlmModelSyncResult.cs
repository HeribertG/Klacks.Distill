// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of a model update.
/// </summary>
/// <param name="SyncedAt">UTC time of the update</param>
/// <param name="Providers">One entry per provider the update went through, in its order</param>
/// <param name="DefaultModelName">Name of the model the update made the default because none was set; null when it set none</param>
/// <param name="SwitchedOffProvidersWithKey">Ids of the providers that hold a key but are switched off, so the update did not ask them</param>
public sealed record LlmModelSyncResult(
    DateTime SyncedAt,
    List<ProviderSyncSummary> Providers,
    string? DefaultModelName,
    List<string> SwitchedOffProvidersWithKey);
