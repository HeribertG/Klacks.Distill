// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The rules the database keeps on the owner-notification tables. The settings row is the single row, its language is one of the
/// four of <see cref="OwnerNotificationLanguages.All"/>, its channel state is a known one, and a paired chat has a pairing time and
/// the other way round. An event has a known kind and a subject key made of lower-case letters, digits, colons and hyphens only
/// (ids and dates, never a name), and the unique partial index allows one unresolved event per kind and key.
/// </summary>
public static class OwnerNotificationCheckConstraints
{
    public const string SettingSingleRowName = "ck_owner_notification_setting_single_row";
    public const string SettingLanguageName = "ck_owner_notification_setting_language";
    public const string SettingChannelStateName = "ck_owner_notification_setting_channel_state";
    public const string SettingPairingName = "ck_owner_notification_setting_pairing";
    public const string EventKindName = "ck_owner_notification_event_kind";
    public const string EventSubjectKeyName = "ck_owner_notification_event_subject_key";
    public const string OpenEventIndexName = "ix_owner_notification_event_open";
    public const string OpenEventFilter = "\"resolved_utc\" IS NULL";

    public static string SettingSingleRow { get; } = $"id = {SingleRowIds.OwnerNotificationSetting}";

    public static string SettingLanguage { get; } =
        $"language IN ({string.Join(", ", OwnerNotificationLanguages.All.Select(language => $"'{language}'"))})";

    public static string SettingChannelState { get; } =
        $"channel_state IN ({string.Join(", ", Enum.GetValues<OwnerNotificationChannelState>().Select(state => (short)state))})";

    public static string SettingPairing { get; } = "(chat_id IS NULL) = (paired_utc IS NULL)";

    public static string EventKind { get; } =
        $"kind IN ({string.Join(", ", Enum.GetValues<OwnerNotificationKind>().Select(kind => (short)kind))})";

    public static string EventSubjectKey { get; } = $"subject_key ~ '^[a-z0-9:-]{{1,{FieldLimits.NotificationSubjectKeyLength}}}$'";
}
