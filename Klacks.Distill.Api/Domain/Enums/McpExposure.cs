// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Whether an assistant skill is visible over MCP. Every skill states it; there is no default. <c>Read</c> is a read-only skill a token
/// may call, <c>Propose</c> is an action skill an external tool may only propose (not offered in delivery M1), <c>Hidden</c> is never
/// offered. The values are not stored.
/// </summary>
public enum McpExposure
{
    Hidden,
    Read,
    Propose,
}
