// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// One Discourse post after the trust boundary: its id, the cleaned user name of its author (may be empty) and its markdown text cut
/// to <see cref="Application.Constants.DiscourseDefaults.MaxRawChars"/> before cleaning (empty for a hidden post the forum sends
/// without text). Its string form shows nothing of it.
/// </summary>
/// <param name="Id">The post id</param>
/// <param name="UserName">The cleaned user name of the author; may be empty</param>
/// <param name="Raw">The post's markdown text, cut; may be empty</param>
internal sealed record DiscoursePost(string Id, string UserName, string Raw)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
