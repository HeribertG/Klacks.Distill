// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <param name="Id">Channel id of the DM or group DM</param>
/// <param name="IsGroup">True for a group DM (mpim)</param>
/// <param name="PartnerUserId">The other person of a DM; null for a group DM</param>
public sealed record SlackConversation(string Id, bool IsGroup, string? PartnerUserId);
