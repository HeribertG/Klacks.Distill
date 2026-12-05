// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database of the integration tests (<c>distill_test</c> only; the guard refuses any other name). A reset migrates it once per run,
/// takes away the refusing trigger of <see cref="UsageTableRefusal"/> in case a killed run left it behind, and empties the tables.
/// </summary>
internal static class TestDatabase
{
    private const string ConnectionVariable = "DISTILL_TEST_DB";
    private const string LocalDefault =
        "Host=localhost;Port=5434;Database=distill_test;Username=postgres;Password=admin";

    private const int MaxColumnSlotsBeforeRecreate = 1000;

    private static bool _migrated;

    internal static string ConnectionString =>
        TestDatabaseGuard.Require(Environment.GetEnvironmentVariable(ConnectionVariable) ?? LocalDefault);

    internal static DbContextOptionsBuilder<DistillDbContext> CreateOptionsBuilder() =>
        Configure(new DbContextOptionsBuilder<DistillDbContext>());

    internal static TBuilder Configure<TBuilder>(TBuilder builder) where TBuilder : DbContextOptionsBuilder
    {
        builder.UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention();
        return builder;
    }

    internal static DistillDbContext CreateContext() => new(CreateOptionsBuilder().Options);

    internal static async Task ResetAsync()
    {
        await using var context = CreateContext();
        await EnsureMigratedAsync(context);
        await UsageTableRefusal.AcceptWritesAsync();

        await context.Database.ExecuteSqlRawAsync(
            "TRUNCATE assistant_message, assistant_action_log, chat_cursor, message_note,message_ref, source_account, llm_usage_day, llm_model_sync_log, llm_model_setting, llm_provider_setting, distill_setting, linked_device_key, profile_picture, speech_setting, owner_notification_event, owner_notification_setting, mcp_call_log, mcp_access_token, mcp_setting CASCADE");
    }

    /// <summary>
    /// Deletes every owner session, so a test starts with none: the owner stays across fixtures and the limit of active sessions counts
    /// them all, also the sessions of other factories and of earlier runs, whatever clock each factory runs on.
    /// </summary>
    internal static async Task EndSessionsAsync()
    {
        await using var context = CreateContext();
        await EnsureMigratedAsync(context);
        await context.Database.ExecuteSqlRawAsync("DELETE FROM owner_session");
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
            await RecreateWhenColumnSlotsRunOutAsync(context);
            await context.Database.MigrateAsync();
            _migrated = true;
        }
    }

    private static async Task RecreateWhenColumnSlotsRunOutAsync(DistillDbContext context)
    {
        var used = await context.Database.SqlQueryRaw<int>(
                "SELECT coalesce(max(a.attnum), 0)::int AS \"Value\" FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid " +
                "JOIN pg_namespace n ON n.oid = c.relnamespace WHERE n.nspname = 'public' AND c.relkind = 'r'")
            .SingleAsync();
        if (used > MaxColumnSlotsBeforeRecreate)
        {
            await context.Database.ExecuteSqlRawAsync("DROP SCHEMA public CASCADE; CREATE SCHEMA public;");
        }
    }
}