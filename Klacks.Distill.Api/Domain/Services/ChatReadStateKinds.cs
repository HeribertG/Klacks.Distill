// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The chat accounts whose notes learn the read state and the answered flag from their source (feature F37, owner decision of
/// 2026-12-10): Telegram and Slack. Mastodon, Signal, WhatsApp, Hacker News, Misskey and Discourse are not asked (yet).
/// </summary>
public static class ChatReadStateKinds
{
    /// <param name="account">The account</param>
    /// <returns>True for a Telegram or Slack chat account</returns>
    public static bool Supports(SourceAccount account) =>
        SourceAccountKinds.IsChat(account) && account.Kind is SourceKind.Telegram or SourceKind.Slack;
}
