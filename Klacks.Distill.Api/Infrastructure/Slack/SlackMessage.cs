// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// One message of a history or replies answer. <see cref="Text"/> lives only in memory and is never logged.
/// <see cref="FirstFileMimeType"/> is the MIME type of the first attached file (never downloaded), used only to label a message
/// without text (design Amendment A).
/// </summary>
public sealed record SlackMessage(
    string Ts, string? UserId, string Text, string? Subtype, string? BotId, string? ThreadTs, int ReplyCount, string? FirstFileMimeType = null);
