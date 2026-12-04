// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The outcome of switching external AI tools on or off: updated, or refused because the installation's configuration forbids MCP,
/// or because the installation runs in the internet mode, where external AI tools follow with their own sign-in (OAuth, delivery M3).
/// </summary>
public enum UpdateMcpSettingsResult
{
    Updated,
    DisabledByConfiguration,
    NotAvailableInInternetMode,
}
