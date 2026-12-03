// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Revokes an MCP token. The answer is false when no token has this id.
/// </summary>
public sealed record RevokeMcpTokenCommand(Guid Id) : IRequest<bool>;
