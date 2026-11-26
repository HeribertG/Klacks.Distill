// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class OwnerAccountRepositoryTests
{
    private const string FirstHash = "hash-one";
    private const string SecondHash = "hash-two";
    private const string ThirdHash = "hash-three";
    private const string FirstStamp = "stamp-one";
    private const string SecondStamp = "stamp-two";
    private const string CheckViolation = "23514";
    private const int SecondRowId = 2;

    private static readonly DateTime Created = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Changed = new(2026, 11, 27, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.RemoveOwnerAsync();

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task No_owner_is_found_before_the_setup()
    {
        await using var context = TestDatabase.CreateContext();

        (await new OwnerAccountRepository(context).FindAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_first_owner_is_stored_and_a_second_one_is_refused_without_changing_the_first()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).TryAddAsync(NewOwner(FirstHash, FirstStamp), CancellationToken.None)).ShouldBeTrue();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).TryAddAsync(NewOwner(SecondHash, SecondStamp), CancellationToken.None)).ShouldBeFalse();
        }

        var stored = await ReadAsync();
        stored.PasswordHash.ShouldBe(FirstHash);
        stored.SecurityStamp.ShouldBe(FirstStamp);
    }

    [Test]
    public async Task Of_two_racing_setups_exactly_one_wins()
    {
        await using var first = TestDatabase.CreateContext();
        await using var second = TestDatabase.CreateContext();

        var results = await Task.WhenAll(
            new OwnerAccountRepository(first).TryAddAsync(NewOwner(FirstHash, FirstStamp), CancellationToken.None),
            new OwnerAccountRepository(second).TryAddAsync(NewOwner(SecondHash, SecondStamp), CancellationToken.None));

        results.Count(added => added).ShouldBe(1);
    }

    [Test]
    public async Task The_database_refuses_an_owner_row_with_another_id()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_account (id, password_hash, security_stamp, created_utc, password_changed_utc) VALUES ({SecondRowId}, 'h', 's', {Created}, {Created})"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task A_password_change_stores_hash_stamp_and_time()
    {
        await SeedAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordAsync(SecondHash, SecondStamp, Changed, CancellationToken.None)).ShouldBeTrue();
        }

        var stored = await ReadAsync();
        stored.PasswordHash.ShouldBe(SecondHash);
        stored.SecurityStamp.ShouldBe(SecondStamp);
        stored.PasswordChangedUtc.ShouldBe(Changed);
        stored.CreatedUtc.ShouldBe(Created);
    }

    [Test]
    public async Task A_rehash_replaces_only_the_hash()
    {
        await SeedAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordHashAsync(FirstHash, SecondHash, CancellationToken.None)).ShouldBeTrue();
        }

        var stored = await ReadAsync();
        stored.PasswordHash.ShouldBe(SecondHash);
        stored.SecurityStamp.ShouldBe(FirstStamp);
        stored.PasswordChangedUtc.ShouldBe(Created);
    }

    [Test]
    public async Task A_rehash_over_a_hash_that_changed_meanwhile_writes_nothing()
    {
        await SeedAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordAsync(SecondHash, SecondStamp, Changed, CancellationToken.None)).ShouldBeTrue();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordHashAsync(FirstHash, ThirdHash, CancellationToken.None)).ShouldBeFalse();
        }

        var stored = await ReadAsync();
        stored.PasswordHash.ShouldBe(SecondHash);
        stored.SecurityStamp.ShouldBe(SecondStamp);
    }

    [Test]
    public async Task A_new_security_stamp_replaces_only_the_stamp()
    {
        await SeedAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SaveSecurityStampAsync(SecondStamp, CancellationToken.None)).ShouldBeTrue();
        }

        var stored = await ReadAsync();
        stored.SecurityStamp.ShouldBe(SecondStamp);
        stored.PasswordHash.ShouldBe(FirstHash);
        stored.PasswordChangedUtc.ShouldBe(Created);
    }

    [Test]
    public async Task Changes_without_an_owner_report_false()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new OwnerAccountRepository(context);

        (await repository.SavePasswordAsync(SecondHash, SecondStamp, Changed, CancellationToken.None)).ShouldBeFalse();
        (await repository.SavePasswordHashAsync(FirstHash, SecondHash, CancellationToken.None)).ShouldBeFalse();
        (await repository.SaveSecurityStampAsync(SecondStamp, CancellationToken.None)).ShouldBeFalse();
    }

    private static OwnerAccount NewOwner(string hash, string stamp) => new()
    {
        Id = SingleRowIds.OwnerAccount, PasswordHash = hash, SecurityStamp = stamp, CreatedUtc = Created, PasswordChangedUtc = Created,
    };

    private static async Task SeedAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(NewOwner(FirstHash, FirstStamp));
        await context.SaveChangesAsync();
    }

    private static async Task<OwnerAccount> ReadAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.OwnerAccounts.AsNoTracking().SingleAsync();
    }
}
