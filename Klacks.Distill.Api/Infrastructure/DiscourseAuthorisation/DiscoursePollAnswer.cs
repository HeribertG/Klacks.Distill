// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;

/// <summary>
/// The checked answer of one poll of the forum: one of the four poll states and, for <c>authorized</c>, the encrypted payload text.
/// Its string form shows the status only, never the payload.
/// </summary>
/// <param name="Status">One of <see cref="DiscourseAuthorisationConstants.PollStatuses"/></param>
/// <param name="Payload">The encrypted payload when authorized, else null</param>
internal sealed record DiscoursePollAnswer(string Status, string? Payload)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Status)).Append(" = ").Append(Status);
        return true;
    }
}
