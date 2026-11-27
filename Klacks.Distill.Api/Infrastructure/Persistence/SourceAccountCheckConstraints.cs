// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The check constraints of <c>source_account</c>. <see cref="KindPair"/> is built from <see cref="SourceAccountKinds.ValidPairs"/>,
/// so adding a pair there is a pending model change: the next migration drops and re-adds this constraint with the new pair, and
/// rows of the new kind can only be stored once that migration ran. <see cref="SlackIds"/> requires both external ids on a Slack row.
/// <see cref="MailMode"/> allows a mail row only with the processing mode Distill. <see cref="TelegramMode"/> allows a Telegram row only
/// with NotifyOnly (owner decision: no Telegram content ever reaches a model). <see cref="TelegramIds"/> requires the api_id and the
/// Telegram user id on a Telegram row.
/// </summary>
public static class SourceAccountCheckConstraints
{
    public const string KindPairName = "ck_source_account_kind_auth_kind";
    public const string SlackIdsName = "ck_source_account_slack_ids";
    public const string MailModeName = "ck_source_account_mail_mode";
    public const string TelegramModeName = "ck_source_account_telegram_mode";
    public const string TelegramIdsName = "ck_source_account_telegram_ids";
    public const string TelegramUserIndexName = "ix_source_account_telegram_user";

    private const string PairSeparator = " OR ";

    public static string KindPair { get; } = string.Join(
        PairSeparator,
        SourceAccountKinds.ValidPairs.Select(pair => $"(kind = {(int)pair.Kind} AND auth_kind = {(int)pair.AuthKind})"));

    public static string MailMode { get; } =
        $"kind <> {(int)SourceKind.Imap} OR processing_mode = {(int)SourceProcessingMode.Distill}";

    public static string SlackIds { get; } =
        $"kind <> {(int)SourceKind.Slack} OR (length(btrim(coalesce(external_team_id, ''))) > 0 AND length(btrim(coalesce(external_user_id, ''))) > 0)";

    public static string TelegramMode { get; } =
        $"kind <> {(int)SourceKind.Telegram} OR processing_mode = {(int)SourceProcessingMode.NotifyOnly}";

    public static string TelegramIds { get; } =
        $"kind <> {(int)SourceKind.Telegram} OR (telegram_api_id IS NOT NULL AND telegram_api_id > 0 AND length(btrim(coalesce(external_user_id, ''))) > 0)";
}
