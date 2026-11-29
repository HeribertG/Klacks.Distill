// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The single <c>profile_picture</c> row: saved bytes come back unchanged with their time, a second save replaces both, a delete
/// removes the row (also when none is stored), the database refuses a second row, and the test reset empties the table.
/// </summary>
[TestFixture]
public class ProfilePictureRepositoryTests
{
    private const string CheckViolation = "23514";
    private const string CheckName = "ck_profile_picture_single_row";
    private const int SecondRowId = 2;
    private const int RaceRounds = 25;

    private static readonly byte[] FirstContent = [0xFF, 0xD8, 0xFF, 0x01, 0x02, 0x00, 0x7F, 0xFF, 0xD9];
    private static readonly byte[] SecondContent = [0xFF, 0xD8, 0xFF, 0xE0, 0x10, 0x20, 0x30, 0xFF, 0xD9];
    private static readonly DateTime First = new DateTime(2026, 11, 29, 8, 0, 0, DateTimeKind.Utc).AddTicks(1_234_560);
    private static readonly DateTime Second = new(2026, 11, 29, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Nothing_is_stored_before_the_first_save()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ProfilePictureRepository(context);

        (await repository.FindAsync(CancellationToken.None)).ShouldBeNull();
        (await repository.FindUpdatedUtcAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_saved_bytes_and_time_are_read_back_unchanged()
    {
        await SaveAsync(FirstContent, First);

        await using var check = TestDatabase.CreateContext();
        var repository = new ProfilePictureRepository(check);
        var found = await repository.FindAsync(CancellationToken.None);

        found.ShouldNotBeNull();
        found.Content.ShouldBe(FirstContent);
        found.UpdatedUtc.ShouldBe(First);
        found.UpdatedUtc.Kind.ShouldBe(DateTimeKind.Utc);
        (await repository.FindUpdatedUtcAsync(CancellationToken.None)).ShouldBe(First);
    }

    [Test]
    public async Task A_second_save_replaces_bytes_and_time_and_keeps_one_row()
    {
        await SaveAsync(FirstContent, First);
        await SaveAsync(SecondContent, Second);

        await using var check = TestDatabase.CreateContext();
        var rows = await check.ProfilePictures.AsNoTracking().ToListAsync();
        rows.Count.ShouldBe(1);
        rows[0].Id.ShouldBe(SingleRowIds.ProfilePicture);
        rows[0].Content.ShouldBe(SecondContent);
        rows[0].UpdatedUtc.ShouldBe(Second);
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
                new ProfilePictureRepository(firstContext).SaveAsync(FirstContent, First, CancellationToken.None),
                new ProfilePictureRepository(secondContext).SaveAsync(SecondContent, Second, CancellationToken.None));

            await using var check = TestDatabase.CreateContext();
            var rows = await check.ProfilePictures.AsNoTracking().ToListAsync();
            rows.Count.ShouldBe(1);
            var stored = rows[0].UpdatedUtc == First ? FirstContent : SecondContent;
            rows[0].Content.ShouldBe(stored);
        }
    }

    [Test]
    public async Task A_delete_removes_the_row_and_a_delete_without_a_row_changes_nothing()
    {
        await SaveAsync(FirstContent, First);

        await using (var context = TestDatabase.CreateContext())
        {
            await new ProfilePictureRepository(context).DeleteAsync(CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var repository = new ProfilePictureRepository(check);
        (await repository.FindAsync(CancellationToken.None)).ShouldBeNull();
        await Should.NotThrowAsync(() => repository.DeleteAsync(CancellationToken.None));
        (await check.ProfilePictures.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_database_refuses_a_picture_row_with_another_id()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO profile_picture (id, content, updated_utc) VALUES ({SecondRowId}, {FirstContent}, {First})"));

        exception.SqlState.ShouldBe(CheckViolation);
        exception.ConstraintName.ShouldBe(CheckName);
    }

    [Test]
    public async Task The_test_reset_empties_the_picture_table()
    {
        await SaveAsync(FirstContent, First);

        await TestDatabase.ResetAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.ProfilePictures.CountAsync()).ShouldBe(0);
    }

    private static async Task SaveAsync(byte[] content, DateTime updatedUtc)
    {
        await using var context = TestDatabase.CreateContext();
        await new ProfilePictureRepository(context).SaveAsync(content, updatedUtc, CancellationToken.None);
    }
}
