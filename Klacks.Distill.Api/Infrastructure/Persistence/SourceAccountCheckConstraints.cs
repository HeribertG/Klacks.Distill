// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The check constraints of <c>source_account</c>. <see cref="KindPair"/> is built from <see cref="SourceAccountKinds.ValidPairs"/>,
/// so adding a pair there is a pending model change: the next migration drops and re-adds this constraint with the new pair, and
/// rows of the new kind can only be stored once that migration ran. <see cref="SlackIds"/> requires both external ids on a Slack row.
/// <see cref="MailMode"/> allows a mail row only with the processing mode Distill.
/// </summary>
public static class SourceAccountCheckConstraints
{
    public const string KindPairName = "ck_source_account_kind_auth_kind";
    public const string SlackIdsName = "ck_source_account_slack_ids";
    public const string MailModeName = "ck_source_account_mail_mode";

    private const string PairSeparator = " OR ";

    public static string KindPair { get; } = string.Join(
        PairSeparator,
        SourceAccountKinds.ValidPairs.Select(pair => $"(kind = {(int)pair.Kind} AND auth_kind = {(int)pair.AuthKind})"));

    public static string MailMode { get; } =
        $"kind <> {(int)SourceKind.Imap} OR processing_mode = {(int)SourceProcessingMode.Distill}";

    public static string SlackIds { get; } =
        $"kind <> {(int)SourceKind.Slack} OR (length(btrim(coalesce(external_team_id, ''))) > 0 AND length(btrim(coalesce(external_user_id, ''))) > 0)";
}
