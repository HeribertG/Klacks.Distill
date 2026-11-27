// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Keeps every database connection of the test project behind the guarded accessor in TestDatabase: only the files
/// named here may build a connection, read the environment or name a database or connection setting.
/// </summary>
[TestFixture]
public class TestDatabaseAccessGuardTests
{
    private const string TestProjectFolder = "Klacks.Distill.Tests";

    private static readonly string[] GuardedTokens =
    [
        "UseNpgsql(",
        "NpgsqlConnection(",
        "NpgsqlDataSource",
        "NpgsqlDataSourceBuilder",
        "GetEnvironmentVariable(",
        "GetEnvironmentVariables(",
        "SetConnectionString(",
        "SetEnvironmentVariable(",
        "DISTILL_TEST_DB",
        "Database=",
        "ConnectionStrings",
        "GetConnectionString(",
    ];

    private static readonly Dictionary<string, string> AllowedFiles = new(StringComparer.Ordinal)
    {
        ["Integration/TestDatabase.cs"] = "the guarded accessor itself; every value passes TestDatabaseGuard.Require",
        ["Integration/TestDatabaseGuard.cs"] = "the guard parses connection strings and never opens one",
        ["Integration/TestDatabaseGuardTests.cs"] = "hands literal strings to the guard only, opens no connection",
        ["Api/DistillApiFactory.cs"] = "replaces the API's DbContext options with TestDatabase.Configure and sets the setting from the guarded accessor",
        ["Api/DistillApiFactoryDatabaseTests.cs"] = "reads back the connection string of the API under test to check it, executes nothing",
        ["Architecture/TestDatabaseAccessGuardTests.cs"] = "lists the guarded tokens",
    };

    [Test]
    public void Only_the_guarded_accessor_builds_connections_or_reads_connection_settings()
    {
        var root = TestProjectRoot();
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Relative: Path.GetRelativePath(root, path).Replace('\\', '/')))
            .Where(file => !file.Relative.StartsWith("bin/", StringComparison.Ordinal)
                           && !file.Relative.StartsWith("obj/", StringComparison.Ordinal)
                           && !AllowedFiles.ContainsKey(file.Relative))
            .SelectMany(file => GuardedTokens
                .Where(token => File.ReadAllText(file.Path).Contains(token, StringComparison.Ordinal))
                .Select(token => $"{file.Relative}: {token}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    private static string TestProjectRoot() =>
        Path.Combine(Directory.GetParent(RepositoryPaths.ApiRoot())!.FullName, TestProjectFolder);
}
