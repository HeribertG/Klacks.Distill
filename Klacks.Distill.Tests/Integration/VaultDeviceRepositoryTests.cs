// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The paired browsers against the test database: a device is added only while fewer than the limit are active (also when two additions
/// run at the same moment), a lookup by hash finds only an active device, the last use is written at most once per interval, a
/// revocation keeps its first time, the list is newest first, a hash is unique, and the database refuses a foreign origin and a name of
/// the wrong length.
/// </summary>
[TestFixture]
public sealed class VaultDeviceRepositoryTests
{
    private const string FirstHash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string SecondHash = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";
    private const string ThirdHash = "aaaaaaaaaaaaaaaabbbbbbbbbbbbbbbbccccccccccccccccdddddddddddddddd";
    private const string ExtensionOrigin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private const string DeviceName = "Work laptop";
    private const int ActiveLimit = 2;
    private const int RaceRounds = 10;
    private const int NameTooLong = VaultDefaults.DeviceNameLength + 1;

    private static readonly DateTime Now = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_device_is_added_only_below_the_limit_and_again_after_a_revocation()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new VaultDeviceRepository(context);
        var first = NewDevice(FirstHash, Now);
        (await repository.AddWithinLimitAsync(first, ActiveLimit, CancellationToken.None)).ShouldBeTrue();
        (await repository.AddWithinLimitAsync(NewDevice(SecondHash, Now), ActiveLimit, CancellationToken.None)).ShouldBeTrue();

        (await repository.AddWithinLimitAsync(NewDevice(ThirdHash, Now), ActiveLimit, CancellationToken.None)).ShouldBeFalse();
        await repository.RevokeAsync(first.Id, Now, CancellationToken.None);

        (await repository.AddWithinLimitAsync(NewDevice(ThirdHash, Now), ActiveLimit, CancellationToken.None)).ShouldBeTrue();
        (await repository.ListAsync(CancellationToken.None)).Count.ShouldBe(ActiveLimit + 1);
    }

    [Test]
    public async Task Two_additions_at_the_same_moment_cannot_both_pass_the_limit()
    {
        for (var round = 0; round < RaceRounds; round++)
        {
            await TestDatabase.ResetAsync();
            await using (var seedContext = TestDatabase.CreateContext())
            {
                await new VaultDeviceRepository(seedContext).AddWithinLimitAsync(NewDevice(FirstHash, Now), ActiveLimit, CancellationToken.None);
            }

            await using var firstContext = TestDatabase.CreateContext();
            await using var secondContext = TestDatabase.CreateContext();

            var results = await Task.WhenAll(
                new VaultDeviceRepository(firstContext).AddWithinLimitAsync(NewDevice(SecondHash, Now), ActiveLimit, CancellationToken.None),
                new VaultDeviceRepository(secondContext).AddWithinLimitAsync(NewDevice(ThirdHash, Now), ActiveLimit, CancellationToken.None));

            results.Count(added => added).ShouldBe(1);
            await using var check = TestDatabase.CreateContext();
            (await check.VaultDevices.CountAsync()).ShouldBe(ActiveLimit);
        }
    }

    [Test]
    public async Task An_active_device_is_found_by_its_hash_and_a_revoked_one_is_not()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new VaultDeviceRepository(context);
        var device = NewDevice(FirstHash, Now);
        await repository.AddWithinLimitAsync(device, VaultDefaults.MaxActiveDevices, CancellationToken.None);

        var found = await repository.FindActiveByHashAsync(FirstHash, CancellationToken.None);
        found.ShouldNotBeNull();
        found.Id.ShouldBe(device.Id);
        found.Name.ShouldBe(DeviceName);
        found.Origin.ShouldBe(ExtensionOrigin);
        (await repository.FindActiveByHashAsync(SecondHash, CancellationToken.None)).ShouldBeNull();

        await repository.RevokeAsync(device.Id, Now, CancellationToken.None);

        (await repository.FindActiveByHashAsync(FirstHash, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_last_use_is_written_only_when_it_is_missing_or_older_than_the_threshold()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new VaultDeviceRepository(context);
        var device = NewDevice(FirstHash, Now);
        await repository.AddWithinLimitAsync(device, VaultDefaults.MaxActiveDevices, CancellationToken.None);
        var interval = TimeSpan.FromSeconds(VaultDefaults.LastUsedWriteIntervalSeconds);
        var later = Now + (interval / 2);
        var muchLater = Now + interval + TimeSpan.FromSeconds(1);

        await repository.TouchLastUsedAsync(device.Id, Now, Now - interval, CancellationToken.None);
        await repository.TouchLastUsedAsync(device.Id, later, later - interval, CancellationToken.None);
        await using (var check = TestDatabase.CreateContext())
        {
            (await check.VaultDevices.AsNoTracking().SingleAsync(row => row.Id == device.Id)).LastUsedUtc.ShouldBe(Now);
        }

        await repository.TouchLastUsedAsync(device.Id, muchLater, muchLater - interval, CancellationToken.None);

        await using var last = TestDatabase.CreateContext();
        (await last.VaultDevices.AsNoTracking().SingleAsync(row => row.Id == device.Id)).LastUsedUtc.ShouldBe(muchLater);
    }

    [Test]
    public async Task A_revocation_keeps_the_first_time_and_is_true_only_for_a_known_device()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new VaultDeviceRepository(context);
        var device = NewDevice(FirstHash, Now);
        await repository.AddWithinLimitAsync(device, VaultDefaults.MaxActiveDevices, CancellationToken.None);

        (await repository.RevokeAsync(device.Id, Now, CancellationToken.None)).ShouldBeTrue();
        (await repository.RevokeAsync(device.Id, Now.AddHours(1), CancellationToken.None)).ShouldBeTrue();
        (await repository.RevokeAsync(Guid.NewGuid(), Now, CancellationToken.None)).ShouldBeFalse();

        await using var check = TestDatabase.CreateContext();
        (await check.VaultDevices.AsNoTracking().SingleAsync(row => row.Id == device.Id)).RevokedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task The_devices_are_listed_newest_first_with_the_revoked_ones()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new VaultDeviceRepository(context);
        var oldest = NewDevice(FirstHash, Now);
        var newest = NewDevice(SecondHash, Now.AddHours(2));
        var middle = NewDevice(ThirdHash, Now.AddHours(1));
        foreach (var device in new[] { oldest, newest, middle })
        {
            await repository.AddWithinLimitAsync(device, VaultDefaults.MaxActiveDevices, CancellationToken.None);
        }

        await repository.RevokeAsync(middle.Id, Now.AddHours(3), CancellationToken.None);

        (await repository.ListAsync(CancellationToken.None)).Select(device => device.Id).ShouldBe([newest.Id, middle.Id, oldest.Id]);
    }

    [Test]
    public async Task A_token_hash_is_unique()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new VaultDeviceRepository(context);
        await repository.AddWithinLimitAsync(NewDevice(FirstHash, Now), VaultDefaults.MaxActiveDevices, CancellationToken.None);

        var failure = await Should.ThrowAsync<DbUpdateException>(
            () => repository.AddWithinLimitAsync(NewDevice(FirstHash, Now), VaultDefaults.MaxActiveDevices, CancellationToken.None));

        ((PostgresException)failure.InnerException!).ConstraintName.ShouldBe(VaultCheckConstraints.DeviceTokenHashIndexName);
    }

    [Test]
    public async Task The_database_refuses_an_origin_that_is_not_an_extension_origin()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            $"INSERT INTO vault_device (id, name, token_hash, origin, created_utc) VALUES (gen_random_uuid(), 'x', '{FirstHash}', 'https://evil.example', now())",
            VaultCheckConstraints.DeviceOriginName);
    }

    [Test]
    public async Task The_database_refuses_an_empty_name()
    {
        await using var context = TestDatabase.CreateContext();

        await ShouldViolateAsync(
            context,
            $"INSERT INTO vault_device (id, name, token_hash, origin, created_utc) VALUES (gen_random_uuid(), '', '{FirstHash}', '{ExtensionOrigin}', now())",
            VaultCheckConstraints.DeviceNameName);
    }

    [Test]
    public async Task The_database_refuses_a_name_beyond_the_column_length()
    {
        await using var context = TestDatabase.CreateContext();

        var failure = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO vault_device (id, name, token_hash, origin, created_utc) VALUES (gen_random_uuid(), repeat('n', {NameTooLong}), '{FirstHash}', '{ExtensionOrigin}', now())"));

        failure.SqlState.ShouldBe(PostgresErrorCodes.StringDataRightTruncation);
    }

    private static VaultDevice NewDevice(string tokenHash, DateTime createdUtc) =>
        new() { Id = Guid.NewGuid(), Name = DeviceName, TokenHash = tokenHash, Origin = ExtensionOrigin, CreatedUtc = createdUtc };

    private static async Task ShouldViolateAsync(DistillDbContext context, string sql, string constraintName)
    {
        var failure = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(sql));

        failure.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        failure.ConstraintName.ShouldBe(constraintName);
    }
}
