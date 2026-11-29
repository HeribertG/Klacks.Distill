// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Why a helper line was refused: a fixed code (<c>HelperFaultCodes</c>) and the JSON field name. It never holds a value of the line,
/// so its two members can be logged as they are. The string form shows the field only: a member named <c>Code</c> is treated as a
/// secret by the string-form guard, so the code is logged by its own placeholder.
/// </summary>
public sealed record HelperLineFault(string Code, string Field)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Field)).Append(" = ").Append(Field);
        return true;
    }
}
