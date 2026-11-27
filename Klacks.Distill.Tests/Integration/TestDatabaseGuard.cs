// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Npgsql;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The single gate every test connection string passes before any statement runs: only the database named exactly
/// distill_test is accepted. PostgreSQL compares the database name of a connection string literally (no case folding),
/// so only the exact lower-case name is allowed; anything else, including a missing name, throws.
/// </summary>
/// <param name="connectionString">The candidate connection string; it is parsed, never opened</param>
internal static class TestDatabaseGuard
{
    internal const string RequiredDatabaseName = "distill_test";

    internal static string Require(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw Refused("the connection string is empty");
        }

        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw Refused("the connection string cannot be parsed");
        }

        var database = builder.Database?.Trim();
        if (!string.Equals(database, RequiredDatabaseName, StringComparison.Ordinal))
        {
            throw Refused($"it names the database '{database}'");
        }

        builder.Database = database;
        return builder.ConnectionString;
    }

    private static InvalidOperationException Refused(string reason) =>
        new($"Tests run only against the database '{RequiredDatabaseName}'; refused because {reason}. No statement was executed.");
}
