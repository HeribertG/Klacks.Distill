// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The single rule on whether messages of a source may reach any AI. Every reader of an account's mode goes through
/// <see cref="EffectiveMode"/>, so no stored value and no API call can switch a kind without AI to <see cref="SourceProcessingMode.Distill"/>.
/// It fails closed: a kind it does not name allows no AI, and a stored mode other than <see cref="SourceProcessingMode.Distill"/>
/// counts as <see cref="SourceProcessingMode.NotifyOnly"/>. Mail is always <see cref="SourceProcessingMode.Distill"/>, whatever is
/// stored: it offers no choice (the database refuses another stored mode for a mail row as well). Slack, Mastodon and Telegram may use
/// AI; such an account is Distill only when it is stored as Distill, and a new Telegram account is stored as NotifyOnly. A Telegram
/// account may be stored as Distill (the user's own switch, owner decision 2026-12-01), but its reader hands out previews only, so
/// <see cref="HandsOutText"/> is false for it and its effective mode stays NotifyOnly: guard, predicate, pass and assistant all follow
/// this one rule. Adding Telegram to <see cref="HandsOutText"/> is the single step that releases Telegram text to a model, and it
/// belongs to the reader change that hands the text out.
/// </summary>
public static class SourceProcessingRules
{
    public static bool AllowsAi(SourceKind kind) => kind is SourceKind.Imap or SourceKind.Slack or SourceKind.Mastodon or SourceKind.Telegram;

    public static bool HandsOutText(SourceKind kind) => kind is SourceKind.Imap or SourceKind.Slack or SourceKind.Mastodon;

    public static SourceProcessingMode EffectiveMode(SourceKind kind, SourceProcessingMode storedMode) =>
        kind == SourceKind.Imap || (AllowsAi(kind) && HandsOutText(kind) && storedMode == SourceProcessingMode.Distill)
            ? SourceProcessingMode.Distill
            : SourceProcessingMode.NotifyOnly;

    public static bool AllowsModeChoice(SourceKind kind) => kind != SourceKind.Imap;
}
