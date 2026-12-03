// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// One resource of the MCP server: a knowledge text of Distill under its address.
/// </summary>
/// <param name="Uri">The address, <c>distill://knowledge/&lt;topic&gt;</c></param>
/// <param name="Name">The topic name in lower snake case</param>
/// <param name="Description">A fixed sentence naming the topic</param>
/// <param name="MimeType">The media type of the text</param>
public sealed record McpResourceDescriptor(string Uri, string Name, string Description, string MimeType);
