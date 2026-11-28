// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The reset of the test database also removes the refusing trigger of <see cref="UsageTableRefusal"/>, so a test run that was killed
/// before its tear-down cannot leave the usage table refusing writes for every later run.
/// </summary>
[TestFixture]
public class TestDatabaseResetTests
{
    private static readonly DateOnly Day = new(2026, 11, 28);

    [TearDown]
    public async Task TearDown() => await UsageTableRefusal.AcceptWritesAsync();

    [Test]
    public async Task A_reset_removes_a_refusing_trigger_a_killed_run_left_behind()
    {
        await TestDatabase.ResetAsync();
        await UsageTableRefusal.RefuseWritesAsync(UsageTableRefusal.DiskFullState);

        await TestDatabase.ResetAsync();

        await using var context = TestDatabase.CreateContext();
        await Should.NotThrowAsync(() => new LlmUsageRepository(context).AddAsync(Day, 1, 1, CancellationToken.None));
    }
}
