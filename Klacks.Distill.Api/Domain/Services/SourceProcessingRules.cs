// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The single rule on whether messages of a source may reach any AI. Every reader of an account's mode goes through
/// <see cref="EffectiveMode"/>, so no stored value and no API call can switch a kind without AI to <see cref="SourceProcessingMode.Distill"/>.
/// It fails closed: a kind it does not name allows no AI, and a stored mode other than <see cref="SourceProcessingMode.Distill"/>
/// counts as <see cref="SourceProcessingMode.NotifyOnly"/>. Mail is always <see cref="SourceProcessingMode.Distill"/>, whatever is
/// stored: it offers no choice (the database refuses another stored mode for a mail row as well). Slack, Mastodon, Hacker News, Discourse, Misskey and Telegram may use
/// AI; such an account is Distill only when it is stored as Distill, and a new Telegram account is stored as NotifyOnly: for Telegram
/// it is the user's own switch per account (owner decision 2026-12-01), and only then does its reader hand out text. Guard,
/// predicate, pass, reader and assistant all follow this one rule. <see cref="HandsOutText"/> is the single switch that releases the
/// text of a kind to a model; Telegram is on it since the reader hands out the capped body and its context for such an account.
/// </summary>
public static class SourceProcessingRules
{
    public static bool AllowsAi(SourceKind kind) =>
        kind is SourceKind.Imap or SourceKind.Slack or SourceKind.Mastodon or SourceKind.Telegram or SourceKind.HackerNews
            or SourceKind.Discourse or SourceKind.Misskey;

    public static bool HandsOutText(SourceKind kind) =>
        kind is SourceKind.Imap or SourceKind.Slack or SourceKind.Mastodon or SourceKind.Telegram or SourceKind.HackerNews
            or SourceKind.Discourse or SourceKind.Misskey;

    public static SourceProcessingMode EffectiveMode(SourceKind kind, SourceProcessingMode storedMode) =>
        kind == SourceKind.Imap || (AllowsAi(kind) && HandsOutText(kind) && storedMode == SourceProcessingMode.Distill)
            ? SourceProcessingMode.Distill
            : SourceProcessingMode.NotifyOnly;

    public static bool AllowsModeChoice(SourceKind kind) => kind != SourceKind.Imap;
}
