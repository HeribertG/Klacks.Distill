// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The check constraints of <c>source_account</c>. <see cref="KindPair"/> is built from <see cref="SourceAccountKinds.ValidPairs"/>,
/// so adding a pair there is a pending model change: the next migration drops and re-adds this constraint with the new pair, and
/// rows of the new kind can only be stored once that migration ran. <see cref="SlackIds"/> requires both external ids on a Slack row.
/// <see cref="MailMode"/> allows a mail row only with the processing mode Distill. <see cref="TelegramIds"/> requires the api_id and the
/// Telegram user id on a Telegram row; a Telegram row has no mode check (owner decision 2026-12-01: AI only when the user switches it on). <see cref="LinkedDeviceMode"/>, <see cref="LinkedDeviceIds"/> and
/// <see cref="LinkedDeviceNoBacklog"/> allow a WhatsApp or Signal row only as NotifyOnly, with a keyed own id and without backlog
/// values. <see cref="MastodonIds"/> requires a host, TLS, port 443 and a numeric account id on a Mastodon row (the host itself is
/// checked by code); the filtered unique index on kind, host and account id keeps one account per instance and Mastodon account.
/// A Mastodon row has no mode check: it may be Distill or NotifyOnly. <see cref="HackerNewsIds"/> requires an empty protected secret
/// and host on a Hacker News row, an HN user name as its external user id and the same value as its user name; the filtered unique index
/// on kind and external user id keeps one account per HN user (case-sensitive). A Hacker News row has no mode check either.
/// <see cref="DiscourseIds"/> requires a host, TLS, port 443, a forum user id of 1 to 18 digits without a leading zero, a client id of
/// 32 lower-case hex characters and a non-empty protected key on a Discourse row (the host itself is checked by code); the filtered
/// unique index on kind, host and forum user id keeps one account per forum and forum user. A Discourse row has no mode check.
/// <see cref="MisskeyIds"/> requires a host, TLS, port 443, a Misskey user id of 10 to 26 ASCII letters and digits and a non-empty
/// protected token on a Misskey row (the host itself is checked by code); the filtered unique index on kind, host and user id keeps one
/// account per server and Misskey user. A Misskey row has no mode check and no team id.
/// </summary>
public static class SourceAccountCheckConstraints
{
    public const string KindPairName = "ck_source_account_kind_auth_kind";
    public const string SlackIdsName = "ck_source_account_slack_ids";
    public const string MailModeName = "ck_source_account_mail_mode";
    public const string TelegramIdsName = "ck_source_account_telegram_ids";
    public const string TelegramUserIndexName = "ix_source_account_telegram_user";
    public const string LinkedDeviceModeName = "ck_source_account_linked_device_mode";
    public const string LinkedDeviceIdsName = "ck_source_account_linked_device_ids";
    public const string LinkedDeviceNoBacklogName = "ck_source_account_linked_device_no_backlog";
    public const string LinkedDeviceUserIndexName = "ix_source_account_linked_device_user";
    public const string MastodonIdsName = "ck_source_account_mastodon_ids";
    public const string MastodonUserIndexName = "ix_source_account_mastodon_user";
    public const string HackerNewsIdsName = "ck_source_account_hacker_news_ids";
    public const string HackerNewsUserIndexName = "ix_source_account_hacker_news_user";
    public const string DiscourseIdsName = "ck_source_account_discourse_ids";
    public const string DiscourseUserIndexName = "ix_source_account_discourse_user";
    public const string MisskeyIdsName = "ck_source_account_misskey_ids";
    public const string MisskeyUserIndexName = "ix_source_account_misskey_user";

    private const string PairSeparator = " OR ";

    private static readonly string LinkedDeviceKinds = $"{(int)SourceKind.WhatsApp}, {(int)SourceKind.Signal}";

    public static string KindPair { get; } = string.Join(
        PairSeparator,
        SourceAccountKinds.ValidPairs.Select(pair => $"(kind = {(int)pair.Kind} AND auth_kind = {(int)pair.AuthKind})"));

    public static string MailMode { get; } =
        $"kind <> {(int)SourceKind.Imap} OR processing_mode = {(int)SourceProcessingMode.Distill}";

    public static string SlackIds { get; } =
        $"kind <> {(int)SourceKind.Slack} OR (length(btrim(coalesce(external_team_id, ''))) > 0 AND length(btrim(coalesce(external_user_id, ''))) > 0)";

    public static string TelegramIds { get; } =
        $"kind <> {(int)SourceKind.Telegram} OR (telegram_api_id IS NOT NULL AND telegram_api_id > 0 AND length(btrim(coalesce(external_user_id, ''))) > 0)";

    public static string LinkedDeviceMode { get; } =
        $"kind NOT IN ({LinkedDeviceKinds}) OR processing_mode = {(int)SourceProcessingMode.NotifyOnly}";

    public static string LinkedDeviceIds { get; } =
        $"kind NOT IN ({LinkedDeviceKinds}) OR coalesce(external_user_id, '') ~ '^[A-Z2-7]{{{LinkedDeviceMessageId.KeyLength}}}$'";

    public static string LinkedDeviceNoBacklog { get; } =
        $"kind NOT IN ({LinkedDeviceKinds}) OR (chat_backlog_boundary_utc IS NULL AND chat_backlog_taken = 0 AND chat_backlog_closed_utc IS NULL)";

    public static string LinkedDeviceUserFilter { get; } = $"\"kind\" IN ({LinkedDeviceKinds})";

    public static string MastodonIds { get; } =
        $"kind <> {(int)SourceKind.Mastodon} OR (length(btrim(host)) > 0 AND use_ssl = true AND port = {NetworkDefaults.HttpsPort} " +
        $"AND coalesce(external_user_id, '') ~ '^[0-9]{{1,{MastodonId.MaxLength}}}$')";

    public static string MastodonUserFilter { get; } = $"\"kind\" = {(int)SourceKind.Mastodon}";

    public static string HackerNewsIds { get; } =
        $"kind <> {(int)SourceKind.HackerNews} OR (protected_secret = '' AND host = '' " +
        $"AND coalesce(external_user_id, '') ~ '^[A-Za-z0-9_-]{{1,{HackerNewsUserName.MaxLength}}}$' AND user_name = external_user_id)";

    public static string HackerNewsUserFilter { get; } = $"\"kind\" = {(int)SourceKind.HackerNews}";

    public static string DiscourseIds { get; } =
        $"kind <> {(int)SourceKind.Discourse} OR (length(btrim(host)) > 0 AND use_ssl = true AND port = {NetworkDefaults.HttpsPort} " +
        $"AND coalesce(external_user_id, '') ~ '^[1-9][0-9]{{0,{DiscourseId.MaxLength - 1}}}$' " +
        "AND coalesce(external_team_id, '') ~ '^[0-9a-f]{32}$' AND length(protected_secret) > 0)";

    public static string DiscourseUserFilter { get; } = $"\"kind\" = {(int)SourceKind.Discourse}";

    public static string MisskeyIds { get; } =
        $"kind <> {(int)SourceKind.Misskey} OR (length(btrim(host)) > 0 AND use_ssl = true AND port = {NetworkDefaults.HttpsPort} " +
        $"AND coalesce(external_user_id, '') ~ '^[0-9A-Za-z]{{{MisskeyId.MinLength},{MisskeyId.MaxLength}}}$' AND length(protected_secret) > 0)";

    public static string MisskeyUserFilter { get; } = $"\"kind\" = {(int)SourceKind.Misskey}";
}
