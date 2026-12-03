// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The outcome of switching external AI tools on or off: updated, or refused because the installation's configuration forbids MCP.
/// </summary>
public enum UpdateMcpSettingsResult
{
    Updated,
    DisabledByConfiguration,
}
