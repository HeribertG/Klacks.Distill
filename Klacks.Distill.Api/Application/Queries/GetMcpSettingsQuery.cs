// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads the MCP main switch and whether the server configuration allows MCP at all.
/// </summary>
public sealed record GetMcpSettingsQuery : IRequest<McpSettingsSummary>;
