// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class DistillSettingsRepositoryTests
{
    private const string FirstLanguage = "de";
    private const string SecondLanguage = "en-GB";
    private const int FirstBudget = 1_000;
    private const int SecondBudget = 0;
    private const string CheckViolation = "23514";
    private const int SecondRowId = 2;
    private const int RaceRounds = 25;

    private static readonly DateTime First = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Second = new(2026, 11, 27, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Nothing_is_stored_before_the_first_save()
    {
        await using var context = TestDatabase.CreateContext();

        (await new DistillSettingsRepository(context).FindAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_first_save_inserts_the_single_row_and_a_second_save_replaces_its_values()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveAsync(FirstLanguage, FirstBudget, null, First, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveAsync(SecondLanguage, SecondBudget, null, Second, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var rows = await check.DistillSettings.AsNoTracking().ToListAsync();
        rows.Count.ShouldBe(1);
        rows[0].Id.ShouldBe(SingleRowIds.DistillSetting);
        rows[0].NoteLanguage.ShouldBe(SecondLanguage);
        rows[0].DailyTokenBudget.ShouldBe(SecondBudget);
        rows[0].UpdatedUtc.ShouldBe(Second);
    }

    [Test]
    public async Task The_saved_row_is_found()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveAsync(FirstLanguage, FirstBudget, null, First, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var found = await new DistillSettingsRepository(check).FindAsync(CancellationToken.None);

        found.ShouldNotBeNull();
        found.NoteLanguage.ShouldBe(FirstLanguage);
        found.DailyTokenBudget.ShouldBe(FirstBudget);
    }

    [Test]
    public async Task Two_simultaneous_first_saves_both_finish_and_leave_one_row_holding_one_of_the_two_inputs()
    {
        for (var round = 0; round < RaceRounds; round++)
        {
            await TestDatabase.ResetAsync();
            await using var firstContext = TestDatabase.CreateContext();
            await using var secondContext = TestDatabase.CreateContext();

            await Task.WhenAll(
                new DistillSettingsRepository(firstContext).SaveAsync(FirstLanguage, FirstBudget, null, First, CancellationToken.None),
                new DistillSettingsRepository(secondContext).SaveAsync(SecondLanguage, SecondBudget, null, Second, CancellationToken.None));

            await using var check = TestDatabase.CreateContext();
            var rows = await check.DistillSettings.AsNoTracking().ToListAsync();
            rows.Count.ShouldBe(1);
            var stored = (rows[0].NoteLanguage, rows[0].DailyTokenBudget, rows[0].UpdatedUtc);
            stored.ShouldBeOneOf((FirstLanguage, (int?)FirstBudget, First), (SecondLanguage, (int?)SecondBudget, Second));
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_first_save_stores_the_switch_it_is_given_also_when_it_is_off(bool value)
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveAsync(FirstLanguage, FirstBudget, value, First, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await new DistillSettingsRepository(check).FindAsync(CancellationToken.None))!.AssistantPseudonymize.ShouldBe(value);
    }

    [Test]
    public async Task The_first_save_without_a_switch_stores_it_on()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveAsync(FirstLanguage, FirstBudget, null, First, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await new DistillSettingsRepository(check).FindAsync(CancellationToken.None))!.AssistantPseudonymize.ShouldBeTrue();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_save_without_a_switch_keeps_the_stored_switch_and_a_save_with_one_replaces_it(bool stored)
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveAsync(FirstLanguage, FirstBudget, stored, First, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveAsync(SecondLanguage, SecondBudget, null, Second, CancellationToken.None);
        }

        await using (var check = TestDatabase.CreateContext())
        {
            var kept = (await new DistillSettingsRepository(check).FindAsync(CancellationToken.None))!;
            kept.AssistantPseudonymize.ShouldBe(stored);
            kept.NoteLanguage.ShouldBe(SecondLanguage);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveAsync(FirstLanguage, FirstBudget, !stored, First, CancellationToken.None);
        }

        await using var final = TestDatabase.CreateContext();
        (await new DistillSettingsRepository(final).FindAsync(CancellationToken.None))!.AssistantPseudonymize.ShouldBe(!stored);
    }

    [Test]
    public async Task The_database_refuses_a_settings_row_with_another_id()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO distill_setting (id, updated_utc) VALUES ({SecondRowId}, {First})"));

        exception.SqlState.ShouldBe(CheckViolation);
    }
}
