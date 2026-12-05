// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The brake and the sign-in log against the guarded test database (<c>distill_test</c>): a lock outlives the context that wrote it,
/// parallel reservations never pass a limit, a locked way counts and stores nothing, the password way's lock leaves the recovery-code
/// way and a password change open, the sweep keeps every row with a lock or a lock level, the owner's lift removes everything, and the
/// log is paged newest first and swept after 180 days.
/// </summary>
[TestFixture]
public class SignInSecurityRepositoryTests
{
    private const string Address = "203.0.113.7";
    private const int Parallel = 20;

    private static readonly DateTime Now = new(2026, 12, 5, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public Task TearDown() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_lock_written_by_one_context_holds_for_the_next_context()
    {
        var counters = AuthThrottleCounters.ForPassword(Address);
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new AuthThrottleRepository(context);
            for (var attempt = 1; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
            {
                (await repository.ReserveAsync(counters, Now, CancellationToken.None)).LockedScopes.ShouldBeEmpty();
            }

            (await repository.ReserveAsync(counters, Now, CancellationToken.None)).LockedScopes.ShouldBe([AuthThrottleScope.Address]);
        }

        await using var fresh = TestDatabase.CreateContext();
        var refused = await new AuthThrottleRepository(fresh).ReserveAsync(counters, Now.AddMinutes(1), CancellationToken.None);

        refused.IsRefused.ShouldBeTrue();
        refused.RetryAfter.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes - 1));
    }

    [Test]
    public async Task Parallel_reservations_never_pass_the_limit()
    {
        var counters = AuthThrottleCounters.ForPassword(Address);

        var answers = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(async _ =>
        {
            await using var context = TestDatabase.CreateContext();
            return await new AuthThrottleRepository(context).ReserveAsync(counters, Now, CancellationToken.None);
        }));

        answers.Count(answer => !answer.IsRefused).ShouldBe(AuthThrottleDefaults.AddressMaxFailures);
        answers.Count(answer => answer.LockedScopes.Contains(AuthThrottleScope.Address)).ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.AuthThrottles.SingleAsync(entry => entry.Key == AuthThrottleCounters.PasswordPathKey)).Failures
            .ShouldBe(AuthThrottleDefaults.AddressMaxFailures);
    }

    [Test]
    public async Task A_refused_reservation_counts_nothing_and_creates_no_row()
    {
        await LockPasswordPathAsync();
        await using var context = TestDatabase.CreateContext();
        var before = await context.AuthThrottles.AsNoTracking().OrderBy(entry => entry.Key).ToListAsync();

        for (var attempt = 0; attempt < Parallel; attempt++)
        {
            var other = AuthThrottleCounters.ForPassword($"192.0.2.{attempt + 1}");
            (await new AuthThrottleRepository(context).ReserveAsync(other, Now, CancellationToken.None)).IsRefused.ShouldBeTrue();
        }

        var after = await context.AuthThrottles.AsNoTracking().OrderBy(entry => entry.Key).ToListAsync();
        after.Select(entry => (entry.Key, entry.Failures, entry.LockLevel, entry.LockedUntilUtc))
            .ShouldBe(before.Select(entry => (entry.Key, entry.Failures, entry.LockLevel, entry.LockedUntilUtc)));
    }

    [Test]
    public async Task A_locked_password_way_leaves_the_recovery_code_way_and_the_password_change_open()
    {
        await LockPasswordPathAsync();
        await using var context = TestDatabase.CreateContext();
        var repository = new AuthThrottleRepository(context);

        (await repository.ReserveAsync(AuthThrottleCounters.ForPassword("192.0.2.200"), Now, CancellationToken.None)).IsRefused.ShouldBeTrue();
        (await repository.ReserveAsync(AuthThrottleCounters.ForRecoveryCode("192.0.2.200"), Now, CancellationToken.None)).IsRefused.ShouldBeFalse();
        (await repository.ReserveAsync(AuthThrottleCounters.ForPasswordChange(Guid.NewGuid()), Now, CancellationToken.None)).IsRefused.ShouldBeFalse();
    }

    [Test]
    public async Task A_success_removes_the_counters_of_its_way_only()
    {
        await LockPasswordPathAsync();
        await using var context = TestDatabase.CreateContext();
        var repository = new AuthThrottleRepository(context);
        var change = AuthThrottleCounters.ForPasswordChange(Guid.NewGuid());
        await repository.ReserveAsync(change, Now, CancellationToken.None);

        await repository.ClearAsync(AuthThrottleCounters.ForPassword("198.51.100.1"), CancellationToken.None);

        var keys = await context.AuthThrottles.AsNoTracking().Select(entry => entry.Key).ToListAsync();
        keys.ShouldNotContain(AuthThrottleCounters.PasswordPathKey);
        keys.ShouldNotContain(AuthThrottleCounters.AddressKey("198.51.100.1"));
        keys.ShouldContain(AuthThrottleCounters.AddressKey("198.51.100.2"));
        keys.ShouldContain(change[0].Key);
    }

    [Test]
    public async Task The_sweep_keeps_every_row_with_a_lock_or_a_lock_level_and_the_lift_removes_everything()
    {
        await using var context = TestDatabase.CreateContext();
        var old = Now - AuthThrottleCounters.LongestWindow - TimeSpan.FromMinutes(1);
        context.AuthThrottles.AddRange(
            new AuthThrottleEntry { Key = "stale", Failures = 3, WindowStartUtc = old },
            new AuthThrottleEntry { Key = "ended-lock", WindowStartUtc = old, LockedUntilUtc = Now },
            new AuthThrottleEntry { Key = "level", WindowStartUtc = old, LockedUntilUtc = old, LockLevel = 3 },
            new AuthThrottleEntry { Key = "locked", WindowStartUtc = old, LockedUntilUtc = Now.AddMinutes(1) },
            new AuthThrottleEntry { Key = "running-window", Failures = 1, WindowStartUtc = Now.AddMinutes(-1) });
        await context.SaveChangesAsync();
        var repository = new AuthThrottleRepository(context);

        (await repository.DeleteStaleAsync(Now, Now - AuthThrottleCounters.LongestWindow, CancellationToken.None)).ShouldBe(2);
        (await context.AuthThrottles.AsNoTracking().Select(entry => entry.Key).ToListAsync())
            .ShouldBe(["level", "locked", "running-window"], ignoreOrder: true);

        (await repository.ClearAllAsync(CancellationToken.None)).ShouldBe(3);
        (await context.AuthThrottles.AsNoTracking().AnyAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task The_log_is_paged_newest_first_and_rows_older_than_the_retention_are_swept()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SignInEventRepository(context);
        var retention = TimeSpan.FromDays(SignInEventDefaults.RetentionDays);
        var oldest = Event(Now - retention - TimeSpan.FromSeconds(1));
        var edge = Event(Now - retention);
        var young = Event(Now.AddMinutes(-1));
        var newest = Event(Now);
        foreach (var entry in new[] { oldest, edge, young, newest })
        {
            await repository.AddAsync(entry, CancellationToken.None);
        }

        var first = await repository.ListAsync(1, 2, CancellationToken.None);
        var second = await repository.ListAsync(2, 2, CancellationToken.None);

        first.TotalCount.ShouldBe(4);
        first.Items.Select(entry => entry.Id).ShouldBe([newest.Id, young.Id]);
        second.Items.Select(entry => entry.Id).ShouldBe([edge.Id, oldest.Id]);
        context.ChangeTracker.Entries().ShouldBeEmpty();

        (await repository.DeleteOlderThanAsync(Now - retention, CancellationToken.None)).ShouldBe(1);
        (await repository.ListAsync(1, 10, CancellationToken.None)).Items.Select(entry => entry.Id).ShouldBe([newest.Id, young.Id, edge.Id]);
    }

    private static async Task LockPasswordPathAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new AuthThrottleRepository(context);
        for (var attempt = 0; attempt < AuthThrottleDefaults.PasswordPathMaxFailures; attempt++)
        {
            await repository.ReserveAsync(AuthThrottleCounters.ForPassword($"198.51.100.{attempt + 1}"), Now, CancellationToken.None);
        }

        (await context.AuthThrottles.AsNoTracking().SingleAsync(entry => entry.Key == AuthThrottleCounters.PasswordPathKey)).LockLevel
            .ShouldBe(1);
    }

    private static SignInEvent Event(DateTime occurredUtc) => new()
    {
        Id = Guid.NewGuid(),
        OccurredUtc = occurredUtc,
        Kind = SignInEventKind.SignIn,
        Outcome = SignInEventOutcome.Succeeded,
        Method = OwnerAuthMethod.Password,
        Ip = Address,
        DevicePlatform = DevicePlatform.Windows,
        DeviceBrowser = DeviceBrowser.Edge,
    };
}
