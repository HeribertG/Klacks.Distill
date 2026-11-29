// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// Makes the database unreachable while <see cref="Down"/> is set: every connection the contexts open fails with an
/// <see cref="NpgsqlException"/> whose message carries <see cref="Marker"/> (a leak scan can look for it), like a stopped server.
/// </summary>
internal sealed class DatabaseOutageInterceptor : DbConnectionInterceptor
{
    internal const string Marker = "database-outage-marker-3c8d";

    internal volatile bool Down;

    public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
        Down ? throw new NpgsqlException(Marker) : result;

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
        Down ? throw new NpgsqlException(Marker) : ValueTask.FromResult(result);
}
