// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The names of the two owner-notification tables and the columns the two row-locking reads name, and those two reads. They are the
/// only raw SQL of the slice (a row lock has no query-language form): the SQL is assembled from these constants only, and every
/// value goes in as a parameter, never into the text.
/// </summary>
public static class OwnerNotificationTables
{
    public const string SettingTable = "owner_notification_setting";
    public const string EventTable = "owner_notification_event";

    public const string IdColumn = "id";
    public const string KindColumn = "kind";
    public const string DueColumn = "due_utc";
    public const string ReportedColumn = "reported_utc";
    public const string ResolvedColumn = "resolved_utc";

    public const string ValueAlias = "Value";

    public const string LockDueEventsSql =
        $"SELECT {IdColumn} AS \"{ValueAlias}\" FROM {EventTable} WHERE {ResolvedColumn} IS NULL AND {ReportedColumn} IS NULL AND {DueColumn} <= {{0}} AND {KindColumn} = ANY({{1}}) ORDER BY {IdColumn} FOR UPDATE";

    public const string LockSettingSql =
        $"SELECT {IdColumn} AS \"{ValueAlias}\" FROM {SettingTable} WHERE {IdColumn} = {{0}} FOR UPDATE";
}
