// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Who a Slack user token belongs to, from <c>auth.test</c>. <see cref="WorkspaceDomain"/> is shown, never connected to.
/// </summary>
/// <param name="TeamId">Slack team id of the workspace</param>
/// <param name="TeamName">Workspace name</param>
/// <param name="UserId">The owner's own Slack user id</param>
/// <param name="UserName">The owner's Slack user name</param>
/// <param name="WorkspaceDomain">Host part of the workspace address, for example <c>example.slack.com</c>; taken only from a <paramref name="WorkspaceUrl"/> that passed the rule; empty otherwise</param>
/// <param name="WorkspaceUrl">The workspace base URL for open links, only when it passed <see cref="Services.SlackWorkspaceUrlRule"/>; otherwise null</param>
public sealed record SlackIdentity(
    string TeamId, string TeamName, string UserId, string UserName, string WorkspaceDomain, string? WorkspaceUrl = null);
