// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

public sealed record LlmProviderCandidate(
    string ProviderId,
    string ProviderName,
    string BaseUrl,
    string? ApiVersion,
    bool RequiresApiKey,
    string? DocsUrl,
    ProviderCandidateSource Source,
    ProviderConnectivity Connectivity);
