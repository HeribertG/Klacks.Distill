// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The usage repository against the test database: a refused write leaves as <see cref="UsageStorageException"/> around the
/// database's own exception, so the application layer never sees an EF Core or Npgsql type: a transient state (a full disk, which
/// the execution strategy wraps in an invalid-operation exception), a lasting one (missing privilege, an update refusal) and a
/// constraint violation alike.
/// </summary>
[TestFixture]
public class LlmUsageRepositoryTests
{
    private const int InputTokens = 70;
    private const int OutputTokens = 30;
    private const int TwoWrites = 2;

    private static readonly DateOnly Day = new(2026, 11, 28);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown() => await UsageTableRefusal.AcceptWritesAsync();

    [TestCase(UsageTableRefusal.DiskFullState)]
    [TestCase(UsageTableRefusal.InsufficientPrivilegeState)]
    [TestCase(UsageTableRefusal.CheckViolationState)]
    public async Task A_write_the_database_refuses_leaves_as_a_usage_storage_exception_with_the_database_error_inside(string sqlState)
    {
        await UsageTableRefusal.RefuseWritesAsync(sqlState);
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<UsageStorageException>(
            () => new LlmUsageRepository(context).AddAsync(Day, InputTokens, OutputTokens, CancellationToken.None));

        DatabaseErrorIn(exception).ShouldNotBeNull().SqlState.ShouldBe(sqlState);
    }

    [Test]
    public async Task A_write_that_is_accepted_adds_to_the_day()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new LlmUsageRepository(context);

        await repository.AddAsync(Day, InputTokens, OutputTokens, CancellationToken.None);
        await repository.AddAsync(Day, InputTokens, OutputTokens, CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await new LlmUsageRepository(check).GetTotalTokensAsync(Day, CancellationToken.None))
            .ShouldBe(TwoWrites * (InputTokens + OutputTokens));
    }

    [Test]
    public async Task A_negative_count_never_lowers_the_day_and_a_huge_one_is_capped_instead_of_failing()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new LlmUsageRepository(context);

        await repository.AddAsync(Day, InputTokens, OutputTokens, CancellationToken.None);
        await repository.AddAsync(Day, -InputTokens, -OutputTokens, CancellationToken.None);
        var afterNegative = await repository.GetTotalTokensAsync(Day, CancellationToken.None);
        await repository.AddAsync(Day, int.MaxValue, int.MaxValue, CancellationToken.None);
        await repository.AddAsync(Day, int.MaxValue, int.MaxValue, CancellationToken.None);

        afterNegative.ShouldBe(InputTokens + OutputTokens);
        await using var check = TestDatabase.CreateContext();
        (await new LlmUsageRepository(check).GetTotalTokensAsync(Day, CancellationToken.None)).ShouldBe(int.MaxValue);
    }

    [Test]
    public async Task A_web_search_write_adds_its_tokens_and_exactly_one_search_to_the_day_and_a_plain_write_adds_no_search()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new LlmUsageRepository(context);

        await repository.AddWebSearchAsync(Day, InputTokens, OutputTokens, CancellationToken.None);
        await repository.AddAsync(Day, InputTokens, OutputTokens, CancellationToken.None);
        await repository.AddWebSearchAsync(Day, InputTokens, OutputTokens, CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var reader = new LlmUsageRepository(check);
        (await reader.GetWebSearchCountAsync(Day, CancellationToken.None)).ShouldBe(TwoWrites);
        (await reader.GetTotalTokensAsync(Day, CancellationToken.None)).ShouldBe((TwoWrites + 1) * (InputTokens + OutputTokens));
        (await reader.GetWebSearchCountAsync(Day.AddDays(1), CancellationToken.None)).ShouldBe(0);
    }

    [Test]
    public async Task A_web_search_write_the_database_refuses_leaves_as_a_usage_storage_exception_and_counts_no_search()
    {
        await UsageTableRefusal.RefuseWritesAsync(UsageTableRefusal.DiskFullState);
        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<UsageStorageException>(
            () => new LlmUsageRepository(context).AddWebSearchAsync(Day, InputTokens, OutputTokens, CancellationToken.None));

        await UsageTableRefusal.AcceptWritesAsync();
        await using var check = TestDatabase.CreateContext();
        (await new LlmUsageRepository(check).GetWebSearchCountAsync(Day, CancellationToken.None)).ShouldBe(0);
    }

    private static DbException? DatabaseErrorIn(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbException database)
            {
                return database;
            }
        }

        return null;
    }
}
