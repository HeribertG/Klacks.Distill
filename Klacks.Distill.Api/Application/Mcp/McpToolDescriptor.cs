// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// One tool of the MCP server as it is offered to a connected tool: the catalogue name of a skill, its description and the JSON schema
/// of its arguments.
/// </summary>
/// <param name="Name">The catalogue name of the skill</param>
/// <param name="Description">What the skill does, as the assistant sees it</param>
/// <param name="InputSchema">The JSON schema of the arguments</param>
/// <param name="ReadOnly">True when the skill changes nothing</param>
public sealed record McpToolDescriptor(string Name, string Description, JsonElement InputSchema, bool ReadOnly);
