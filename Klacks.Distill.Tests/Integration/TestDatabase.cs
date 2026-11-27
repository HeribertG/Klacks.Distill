// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Tests.Integration;

internal static class TestDatabase
{
    private const string ConnectionVariable = "DISTILL_TEST_DB";
    private const string LocalDefault =
        "Host=localhost;Port=5434;Database=distill_test;Username=postgres;Password=admin";

    private static bool _migrated;

    internal static string ConnectionString =>
        Environment.GetEnvironmentVariable(ConnectionVariable) ?? LocalDefault;

    internal static DistillDbContext CreateContext()
    {
        var connection = ConnectionString;
        var options = new DbContextOptionsBuilder<DistillDbContext>()
            .UseNpgsql(connection)
            .UseSnakeCaseNamingConvention()
            .Options;
        return new DistillDbContext(options);
    }

    internal static async Task ResetAsync()
    {
        await using var context = CreateContext();
        await EnsureMigratedAsync(context);

        await context.Database.ExecuteSqlRawAsync(
            "TRUNCATE chat_cursor, message_note,message_ref, source_account, llm_usage_day, llm_model_setting, llm_provider_setting, distill_setting CASCADE");
    }

    internal static async Task RemoveOwnerAsync()
    {
        await using var context = CreateContext();
        await EnsureMigratedAsync(context);
        await context.Database.ExecuteSqlRawAsync("DELETE FROM owner_account");
    }

    private static async Task EnsureMigratedAsync(DistillDbContext context)
    {
        if (!_migrated)
        {
            await context.Database.MigrateAsync();
            _migrated = true;
        }
    }
}