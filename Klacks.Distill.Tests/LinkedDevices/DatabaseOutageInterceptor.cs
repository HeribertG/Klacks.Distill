// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// Makes the database unreachable while <see cref="Down"/> is set: every connection the contexts open fails with an
/// <see cref="NpgsqlException"/> whose message carries <see cref="Marker"/> (a leak scan can look for it), like a stopped server.
/// <see cref="Refused"/> counts the refused openings, so a test can wait until a write really met the outage.
/// </summary>
internal sealed class DatabaseOutageInterceptor : DbConnectionInterceptor
{
    internal const string Marker = "database-outage-marker-3c8d";

    internal volatile bool Down;

    private int _refused;

    internal int Refused => Volatile.Read(ref _refused);

    public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
        Down ? throw Refuse() : result;

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
        Down ? throw Refuse() : ValueTask.FromResult(result);

    private NpgsqlException Refuse()
    {
        Interlocked.Increment(ref _refused);
        return new NpgsqlException(Marker);
    }
}
