// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// What <c>users.info</c> says about one Slack user: the cleaned display name (empty when Slack gave none) and whether the user is a
/// bot user (<c>is_bot</c>; Slack documents it as false for Slackbot). The string form leaves the name out.
/// </summary>
public sealed record SlackUserInfo(string Name, bool IsBot)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(IsBot)).Append(" = ").Append(IsBot);
        return true;
    }
}
