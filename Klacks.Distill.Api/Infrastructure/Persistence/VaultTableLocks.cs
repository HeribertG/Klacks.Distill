// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The locks a reservation of an entry or an addition of a device takes on <c>vault_entry</c> or <c>vault_device</c> for the rest of its
/// transaction. The mode conflicts with itself, so two such writes count and insert one after the other, while reads of the table (the
/// token lookup, the list) go on.
/// </summary>
public static class VaultTableLocks
{
    public const string EntrySql = $"LOCK TABLE {VaultCheckConstraints.TableEntry} IN SHARE ROW EXCLUSIVE MODE";
    public const string DeviceSql = $"LOCK TABLE {VaultCheckConstraints.TableDevice} IN SHARE ROW EXCLUSIVE MODE";
}
