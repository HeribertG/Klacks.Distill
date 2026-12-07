// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The recovery way on the real database: a session that ended (cancelled meanwhile) neither announces a change nor adds a passkey; a
/// passkey added in a wait gets its own waiting row, which the reminders read and mark once per stage and which goes with the passkey;
/// a reminder row of the sign-in log keeps its end of the wait.
/// </summary>
[TestFixture]
public class RecoveryWayRepositoryTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = "recovery-way-hash", CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task A_session_that_ended_announces_nothing_and_adds_no_passkey()
    {
        var ended = await InsertSessionAsync(revoked: true);

        await using (var context = TestDatabase.CreateContext())
        {
            (await new PendingSecurityChangeRepository(context).AnnounceAsync(
                SignInEventKind.RecoveryCodesRenewed, Guid.Empty, ended, Now, CancellationToken.None)).ShouldBeNull();
            (await new OwnerPasskeyRepository(context).AddAsync(NewPasskey(), PasskeyDefaults.MaxPasskeys, ended, CancellationToken.None))
                .ShouldBeFalse();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.PendingSecurityChanges.CountAsync()).ShouldBe(0);
        (await check.OwnerPasskeys.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_passkey_in_its_wait_is_reminded_once_per_stage_and_its_row_goes_with_it()
    {
        var session = await InsertSessionAsync(revoked: false);
        var passkey = NewPasskey();
        passkey.UntrustedUntilUtc = Now.AddHours(RecoveryRestrictionDefaults.WaitHours);
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerPasskeyRepository(context).AddAsync(passkey, PasskeyDefaults.MaxPasskeys, session, CancellationToken.None)).ShouldBeTrue();
        }

        PendingSecurityChange waiting;
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new PendingSecurityChangeRepository(context);
            waiting = (await repository.ListWaitingAsync(Now, CancellationToken.None)).ShouldHaveSingleItem();
            waiting.Kind.ShouldBe(SignInEventKind.PasskeyAdded);
            waiting.TargetId.ShouldBe(passkey.Id);
            waiting.EffectiveUtc.ShouldBe(passkey.UntrustedUntilUtc.Value);
            (await repository.RemindAsync(waiting.Id, RecoveryRestrictionDefaults.FirstReminderStage, Reminder(waiting), Now, CancellationToken.None)).ShouldBeTrue();
            (await repository.RemindAsync(waiting.Id, RecoveryRestrictionDefaults.FirstReminderStage, Reminder(waiting), Now, CancellationToken.None)).ShouldBeFalse();
            (await repository.RemindAsync(waiting.Id, RecoveryRestrictionDefaults.LastReminderStage, Reminder(waiting), Now, CancellationToken.None)).ShouldBeTrue();
            (await repository.RemindAsync(
                waiting.Id, (short)(RecoveryRestrictionDefaults.LastReminderStage + 1), Reminder(waiting), waiting.EffectiveUtc, CancellationToken.None)).ShouldBeFalse();
        }

        await using (var reminded = TestDatabase.CreateContext())
        {
            (await reminded.SignInEvents.CountAsync(row => row.Outcome == SignInEventOutcome.Reminder)).ShouldBe(2);
            (await reminded.PendingSecurityChanges.SingleAsync()).RemindersSent.ShouldBe(RecoveryRestrictionDefaults.LastReminderStage);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerPasskeyRepository(context).RemoveAsync(passkey.Id, Now, session, false, CancellationToken.None)).ShouldBe(PasskeyRemoval.Removed);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.PendingSecurityChanges.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_reminder_row_of_the_sign_in_log_keeps_its_end_of_the_wait_without_a_method()
    {
        var effectiveUtc = Now.AddHours(RecoveryRestrictionDefaults.LastReminderHoursBefore);
        await using (var context = TestDatabase.CreateContext())
        {
            context.SignInEvents.Add(new SignInEvent
            {
                Id = Guid.NewGuid(),
                OccurredUtc = Now,
                Kind = SignInEventKind.PasskeyAdded,
                Outcome = SignInEventOutcome.Reminder,
                DevicePlatform = DevicePlatform.Unknown,
                DeviceBrowser = DeviceBrowser.Other,
                EffectiveUtc = effectiveUtc,
            });
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        var row = await new SignInEventRepository(check).ListAlertsSinceAsync(Now, CancellationToken.None);
        row.ShouldHaveSingleItem().EffectiveUtc.ShouldBe(effectiveUtc);
        row[0].Method.ShouldBeNull();
    }

    private static async Task<Guid> InsertSessionAsync(bool revoked)
    {
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = OwnerSessionTokens.New().Hash,
            AuthMethod = OwnerAuthMethod.PasswordRecoveryCode,
            RecoveryRestricted = true,
            CreatedUtc = Now.AddMinutes(-1),
            LastSeenUtc = Now.AddMinutes(-1),
            AuthenticatedUtc = Now.AddMinutes(-1),
            IdleExpiresUtc = Now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = Now.AddDays(OwnerSessionDefaults.AbsoluteDays),
            DevicePlatform = DevicePlatform.Windows,
            DeviceBrowser = DeviceBrowser.Edge,
            RevokedUtc = revoked ? Now.AddSeconds(-1) : null,
        };
        await using var context = TestDatabase.CreateContext();
        context.OwnerSessions.Add(session);
        await context.SaveChangesAsync();
        return session.Id;
    }

    private static SignInEvent Reminder(PendingSecurityChange change) => new()
    {
        Id = Guid.NewGuid(),
        OccurredUtc = Now,
        Kind = change.Kind,
        Outcome = SignInEventOutcome.Reminder,
        DevicePlatform = DevicePlatform.Unknown,
        DeviceBrowser = DeviceBrowser.Other,
        EffectiveUtc = change.EffectiveUtc,
    };

    private static OwnerPasskey NewPasskey() => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = SingleRowIds.OwnerAccount,
        CredentialId = [1, 2, 3],
        PublicKey = [4, 5, 6],
        Label = "recovery-way-passkey",
        CreatedUtc = Now,
    };
}
