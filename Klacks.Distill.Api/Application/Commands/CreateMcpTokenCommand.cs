// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Creates a personal MCP token and returns its string once.
/// </summary>
public sealed record CreateMcpTokenCommand(McpTokenInput Input) : IRequest<CreateMcpTokenOutcome>;
