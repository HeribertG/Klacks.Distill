// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Text returned to the model when it calls a skill that was not part of the toolset the turn offered.
/// </summary>

namespace Klacks.Distill.Api.Domain.Constants;

public static class ToolsetMembershipConstants
{
    public const string RejectedResult =
        "This skill is not available in this conversation. Use only the skills that were offered, or answer without a tool.";
}
