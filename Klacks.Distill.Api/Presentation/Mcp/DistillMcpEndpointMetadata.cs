// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// Marks the endpoints mapped for MCP, so the gate recognises a routed MCP request and the endpoint sweeps of the guard tests can count
/// and leave them out.
/// </summary>
public sealed class DistillMcpEndpointMetadata;
