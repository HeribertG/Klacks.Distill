// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for the providers that could be added.
/// </summary>
/// <param name="WebSearch">True also runs one web search; the answer is null while another search or model update runs</param>
public sealed record DiscoverLlmProvidersQuery(bool WebSearch = false) : IRequest<LlmProviderDiscovery?>;
