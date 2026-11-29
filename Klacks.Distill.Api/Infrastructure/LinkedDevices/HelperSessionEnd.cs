// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// How a session ended: the helper exited (also after its stdout ended or its stdin broke), it broke the protocol, it was refused
/// (another network, an unsupported major), it missed a deadline (hello, start), Distill stopped it, or Distill's own handling of a
/// line failed (faulted). <see cref="Code"/> is a fixed fault code or null. The string form shows the kind only: a member named
/// <c>Code</c> is treated as a secret by the string-form guard.
/// </summary>
public sealed record HelperSessionEnd(HelperSessionEndKind Kind, string? Code)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind);
        return true;
    }
}
