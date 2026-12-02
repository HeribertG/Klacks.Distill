// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// One post to examine in a Discourse pass: every new addressed notification of the pass that points to it, and the one with the
/// strongest context (direct message, then reply, then mention; the newest among equals), which gives the kind, the topic title, the
/// author name and the time of the message. Its string form shows no id, name or title.
/// </summary>
/// <param name="PostId">The post id, the external id of the message</param>
/// <param name="Lead">The notification with the strongest context</param>
/// <param name="NotificationIds">The ids of every notification of the pass for this post</param>
internal sealed record DiscourseCandidate(string PostId, DiscourseNotification Lead, IReadOnlyList<string> NotificationIds)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
