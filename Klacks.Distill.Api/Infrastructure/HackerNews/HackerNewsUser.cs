// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// The user record of Hacker News as Distill reads it: the case-sensitive user name and the ids of the user's own stories, polls and
/// comments (valid ids only, in the order of the answer). Its string form shows only the number of ids, never the name.
/// </summary>
/// <param name="Id">The user name, exactly as Hacker News spells it</param>
/// <param name="Submitted">The ids of the user's own items</param>
public sealed record HackerNewsUser(string Id, IReadOnlyList<string> Submitted)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Submitted)).Append(" = ").Append(Submitted.Count);
        return true;
    }
}
