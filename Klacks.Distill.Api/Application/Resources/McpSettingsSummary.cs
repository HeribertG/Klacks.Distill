// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The MCP main switch as the web UI sees it.
/// </summary>
/// <param name="Enabled">Whether external AI tools may use the MCP endpoint (off when nothing is stored)</param>
/// <param name="AllowedByConfiguration">False when the installation's configuration forbids MCP altogether</param>
/// <param name="InternetMode">True when the installation runs in the internet mode: MCP stays off until its own sign-in (OAuth) exists</param>
public sealed record McpSettingsSummary(bool Enabled, bool AllowedByConfiguration, bool InternetMode);
