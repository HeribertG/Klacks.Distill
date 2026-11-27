// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// One match of <c>search.messages</c>. <see cref="Text"/> lives only in memory and is never logged.
/// </summary>
public sealed record SlackSearchMatch(string ChannelId, string ChannelName, string Ts, string? UserId, string Text);
