// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Presentation.Hosting;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The reset from the server's command line against the guarded test database: it removes the owner with its sessions and passkeys, lifts every lock
/// and writes one <c>SignInReset</c> row, like <c>reset-password.ps1</c>; without an owner it still lifts the locks; the check alone
/// changes nothing. The switch runs only as the first argument, the confirmation is a second switch, and neither reaches the
/// configuration.
/// </summary>
[TestFixture]
public class OwnerResetTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task The_reset_removes_the_owner_and_its_sessions_lifts_every_lock_and_logs_one_row()
    {
        await SeedOwnerWithSessionAndLockAsync();
        await using var context = TestDatabase.CreateContext();
        var reset = new OwnerReset(context);
        (await reset.OwnerExistsAsync(CancellationToken.None)).ShouldBeTrue();

        (await reset.ResetAsync(Now, CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(0);
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
        (await check.OwnerPasskeys.CountAsync()).ShouldBe(0);
        (await check.AuthThrottles.CountAsync()).ShouldBe(0);
        var logged = await check.SignInEvents.SingleAsync();
        logged.Kind.ShouldBe(SignInEventKind.SignInReset);
        logged.Outcome.ShouldBe(SignInEventOutcome.Succeeded);
        logged.OccurredUtc.ShouldBe(Now);
        logged.Ip.ShouldBeNull();
    }

    [Test]
    public async Task Without_an_owner_the_reset_still_lifts_every_lock()
    {
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.AuthThrottles.Add(new AuthThrottleEntry { Key = "pw:global", Failures = 3, WindowStartUtc = Now });
            await seed.SaveChangesAsync();
        }

        await using var context = TestDatabase.CreateContext();
        (await new OwnerReset(context).ResetAsync(Now, CancellationToken.None)).ShouldBeFalse();

        await using var check = TestDatabase.CreateContext();
        (await check.AuthThrottles.CountAsync()).ShouldBe(0);
        (await check.SignInEvents.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_check_alone_changes_nothing()
    {
        await SeedOwnerWithSessionAndLockAsync();
        await using var context = TestDatabase.CreateContext();

        (await new OwnerReset(context).OwnerExistsAsync(CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerAccounts.CountAsync()).ShouldBe(1);
        (await check.AuthThrottles.CountAsync()).ShouldBe(1);
        (await check.SignInEvents.CountAsync()).ShouldBe(0);
    }

    [TestCase(new[] { "--reset-owner" }, true, false)]
    [TestCase(new[] { "--reset-owner", "--confirm" }, true, true)]
    [TestCase(new[] { "--urls", "http://127.0.0.1:5080", "--reset-owner" }, false, false)]
    [TestCase(new[] { "--Reset-Owner", "--confirm" }, false, true)]
    [TestCase(new[] { "--reset-owner", "--environment", "Production", "--confirm" }, true, false)]
    [TestCase(new[] { "--confirm" }, false, false)]
    [TestCase(new string[0], false, false)]
    public void The_reset_runs_only_with_the_switch_first(string[] args, bool requested, bool confirmed)
    {
        OwnerResetCommandLine.IsRequested(args).ShouldBe(requested);
        OwnerResetCommandLine.IsConfirmed(args).ShouldBe(confirmed);
    }

    [Test]
    public void The_switches_never_reach_the_configuration()
    {
        OwnerResetCommandLine.ConfigurationArguments(["--reset-owner", "--confirm", "--environment", "Production"])
            .ShouldBe(["--environment", "Production"]);
    }

    private static async Task SeedOwnerWithSessionAndLockAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = new AspNetOwnerPasswordHasher().Hash("reset-test-password-1"),
            CreatedUtc = Now,
            PasswordChangedUtc = Now,
        });
        context.OwnerSessions.Add(new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = OwnerSessionTokens.New().Hash,
            AuthMethod = OwnerAuthMethod.Password,
            CreatedUtc = Now.AddMinutes(-1),
            LastSeenUtc = Now.AddMinutes(-1),
            AuthenticatedUtc = Now.AddMinutes(-1),
            IdleExpiresUtc = Now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = Now.AddDays(OwnerSessionDefaults.AbsoluteDays),
        });
        context.OwnerPasskeys.Add(new OwnerPasskey
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            CredentialId = [1, 2, 3],
            PublicKey = [4, 5, 6],
            Label = "reset-test-passkey",
            CreatedUtc = Now,
        });
        context.AuthThrottles.Add(new AuthThrottleEntry { Key = "pw:ip:203.0.113.9", Failures = 5, WindowStartUtc = Now, LockedUntilUtc = Now.AddMinutes(15) });
        await context.SaveChangesAsync();
    }
}
