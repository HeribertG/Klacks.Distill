// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Lists every MCP token, newest first, with its state and its recent call count; never the token string or its hash.
/// </summary>
public sealed record ListMcpTokensQuery : IRequest<List<McpTokenSummary>>;
