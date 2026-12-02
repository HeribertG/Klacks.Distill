// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// What the probe of a forum found: the kind, the cleaned forum title when it is a Discourse forum, and the seconds to wait when rate
/// limited. Its string form shows the kind only.
/// </summary>
/// <param name="Kind">What the probe found</param>
/// <param name="Title">The cleaned forum title, or null</param>
/// <param name="RetryAfterSeconds">Seconds to wait when rate limited</param>
internal sealed record DiscourseProbe(DiscourseProbeKind Kind, string? Title = null, int? RetryAfterSeconds = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind);
        return true;
    }
}
