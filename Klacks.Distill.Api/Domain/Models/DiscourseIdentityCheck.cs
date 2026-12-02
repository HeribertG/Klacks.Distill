// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The answer of the identity check of a Discourse user API key. Its string form shows the kind only.
/// </summary>
/// <param name="Kind">What the check found</param>
/// <param name="Identity">The owner's identity on the forum when <see cref="DiscourseIdentityCheckKind.Found"/></param>
/// <param name="RetryAfterSeconds">The seconds the forum asked to wait when rate limited</param>
public sealed record DiscourseIdentityCheck(DiscourseIdentityCheckKind Kind, DiscourseIdentity? Identity = null, int? RetryAfterSeconds = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind);
        return true;
    }
}
