// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// What the probe of a server address found: the kind, the cleaned server name when it is a usable Misskey server, and the seconds
/// to wait when rate limited. Its string form shows the kind only.
/// </summary>
/// <param name="Kind">What the probe found</param>
/// <param name="ServerName">The cleaned server name (may be empty) when <see cref="MisskeyProbeKind.Ok"/>, else null</param>
/// <param name="RetryAfterSeconds">Seconds to wait when rate limited</param>
internal sealed record MisskeyProbe(MisskeyProbeKind Kind, string? ServerName = null, int? RetryAfterSeconds = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind);
        return true;
    }
}
