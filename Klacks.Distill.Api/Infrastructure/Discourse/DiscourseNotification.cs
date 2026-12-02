// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// One addressed Discourse notification after the trust boundary: its id, the post it points to, what it says about the owner, the
/// cleaned topic title, the cleaned name of the post's author and the creation time (UTC). Its string form shows the kind only, never
/// an id, a name or a title.
/// </summary>
/// <param name="Id">The notification id (a <see cref="Domain.Services.DiscourseId"/>)</param>
/// <param name="PostId">The id of the post behind it (a <see cref="Domain.Services.DiscourseId"/>)</param>
/// <param name="Kind">Mention, reply or direct message</param>
/// <param name="TopicTitle">The cleaned topic title; may be empty</param>
/// <param name="OriginalUserName">The cleaned user name of the post's author</param>
/// <param name="CreatedUtc">When the notification was created, Kind Utc</param>
internal sealed record DiscourseNotification(
    string Id, string PostId, NetworkNotificationKind Kind, string TopicTitle, string OriginalUserName, DateTime CreatedUtc)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Kind)).Append(" = ").Append(Kind);
        return true;
    }
}
