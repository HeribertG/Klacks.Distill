// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authentication;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// The options of the MCP token scheme; it has none of its own beyond the framework's scheme options.
/// </summary>
public sealed class DistillMcpTokenSchemeOptions : AuthenticationSchemeOptions;
