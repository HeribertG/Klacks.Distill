// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A provider a web search proposed, after every rule of the answer parser; never stored, only offered.
/// </summary>
/// <param name="ProviderId">The id Distill made from the host, never one from the answer</param>
/// <param name="ProviderName">Cleaned display name</param>
/// <param name="BaseUrl">Normalised https endpoint with a trailing slash</param>
/// <param name="DocsUrl">Documentation page on the same registrable domain, or null</param>
/// <param name="RequiresApiKey">Whether the provider says it needs a key</param>
public sealed record WebProviderProposal(string ProviderId, string ProviderName, string BaseUrl, string? DocsUrl, bool RequiresApiKey);
