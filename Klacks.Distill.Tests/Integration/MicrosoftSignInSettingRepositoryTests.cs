// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public sealed class MicrosoftSignInSettingRepositoryTests
{
    private const string FirstId = "22222222-2222-2222-2222-222222222222";
    private const string SecondId = "33333333-3333-3333-3333-333333333333";
    private static readonly DateTime Now = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public Task TearDown() => TestDatabase.ResetAsync();

    [Test]
    public async Task Without_a_row_there_is_no_own_id()
    {
        await using var context = TestDatabase.CreateContext();

        (await new MicrosoftSignInSettingRepository(context).FindClientIdAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task An_own_id_is_stored_and_replaced_in_the_single_row()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new MicrosoftSignInSettingRepository(context);

        await repository.SetClientIdAsync(FirstId, Now, CancellationToken.None);
        await repository.SetClientIdAsync(SecondId, Now.AddMinutes(1), CancellationToken.None);

        (await repository.FindClientIdAsync(CancellationToken.None)).ShouldBe(SecondId);
        (await context.MicrosoftSignInSettings.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Clearing_removes_the_own_id_and_is_harmless_twice()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new MicrosoftSignInSettingRepository(context);
        await repository.SetClientIdAsync(FirstId, Now, CancellationToken.None);

        await repository.ClearAsync(CancellationToken.None);
        await repository.ClearAsync(CancellationToken.None);

        (await repository.FindClientIdAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_reset_of_the_test_database_removes_a_stored_own_id()
    {
        await using var context = TestDatabase.CreateContext();
        await new MicrosoftSignInSettingRepository(context).SetClientIdAsync(FirstId, Now, CancellationToken.None);

        await TestDatabase.ResetAsync();

        (await new MicrosoftSignInSettingRepository(context).FindClientIdAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_database_refuses_a_second_row_and_an_empty_id()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(context, "INSERT INTO microsoft_sign_in_setting (id, client_id, updated_utc) VALUES (2, 'abc', now())",
            MicrosoftSignInCheckConstraints.SettingSingleRowName);
        await ShouldViolateAsync(context, "INSERT INTO microsoft_sign_in_setting (id, client_id, updated_utc) VALUES (1, '', now())",
            MicrosoftSignInCheckConstraints.SettingClientIdName);
    }

    private static async Task ShouldViolateAsync(DbContext context, string sql, string constraint)
    {
        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(sql));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe(constraint);
    }
}
