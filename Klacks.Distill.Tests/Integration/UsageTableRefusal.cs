// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Makes the test database itself refuse every insert and update of <c>llm_usage_day</c> with a PostgreSQL error of a chosen state
/// (a row trigger that raises it), so the real usage repository meets a real refusal; reads keep working. Every test that refuses
/// writes accepts them again in its tear-down.
/// </summary>
internal static class UsageTableRefusal
{
    internal const string DiskFullState = "53100";
    internal const string InsufficientPrivilegeState = "42501";
    internal const string CheckViolationState = "23514";

    private const string FunctionName = "distill_test_refuse_usage";

    internal static async Task RefuseWritesAsync(string sqlState)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            $"CREATE OR REPLACE FUNCTION {FunctionName}() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN " +
            $"RAISE EXCEPTION 'usage refused by the test' USING ERRCODE = '{sqlState}'; END $$; " +
            $"DROP TRIGGER IF EXISTS {FunctionName} ON llm_usage_day; " +
            $"CREATE TRIGGER {FunctionName} BEFORE INSERT OR UPDATE ON llm_usage_day FOR EACH ROW EXECUTE FUNCTION {FunctionName}();");
    }

    internal static async Task AcceptWritesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            $"DROP TRIGGER IF EXISTS {FunctionName} ON llm_usage_day; DROP FUNCTION IF EXISTS {FunctionName}();");
    }
}
