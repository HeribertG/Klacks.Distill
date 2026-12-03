// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The outcome of creating an MCP token: created, or one of the fixed refusals (a label that is empty, too long or holds a control
/// character; an access mode the delivery does not offer; ten active tokens already).
/// </summary>
public enum CreateMcpTokenResult
{
    Created,
    LabelInvalid,
    AccessModeNotAvailable,
    TooManyTokens,
}
