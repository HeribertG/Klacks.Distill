// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

public sealed record LlmProviderSummary(
    string ProviderId,
    string ProviderName,
    string? BaseUrl,
    bool RequiresApiKey,
    bool HasApiKey,
    bool IsEnabled,
    string? ApiVersion,
    int Priority);
