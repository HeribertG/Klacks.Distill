// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The security alerts of delivery L10 against the test database: the ledger accepts the kind <c>Security</c> and its key, the claim
/// marks an open alert reported and resolved once only, the release makes it open and due again, the window count sees the reported
/// alerts of one group only, and the sign-in log is read since a moment and by id.
/// </summary>
[TestFixture]
public class SecurityAlertRepositoryTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task An_alert_is_claimed_once_released_and_counted_by_its_group()
    {
        var change = Alert(SecurityAlertKey.ChangePrefix + Guid.NewGuid().ToString("N"));
        var lockAlert = Alert(SecurityAlertKey.LockPrefix + Guid.NewGuid().ToString("N"));
        await using (var context = TestDatabase.CreateContext())
        {
            context.OwnerNotificationEvents.AddRange(change, lockAlert);
            await context.SaveChangesAsync();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            var alerts = new SecurityAlertRepository(context);
            (await alerts.ClaimAsync([change.Id], Now, CancellationToken.None)).ShouldBe(1);
            (await alerts.ClaimAsync([change.Id], Now, CancellationToken.None)).ShouldBe(0);
            (await alerts.CountReportedSinceAsync(SecurityAlertKey.ChangePrefix, Now.AddMinutes(-1), CancellationToken.None)).ShouldBe(1);
            (await alerts.CountReportedSinceAsync(SecurityAlertKey.LockPrefix, Now.AddMinutes(-1), CancellationToken.None)).ShouldBe(0);
            (await alerts.ListKeysSinceAsync(Now.AddHours(-1), CancellationToken.None)).ShouldBe([change.SubjectKey, lockAlert.SubjectKey], ignoreOrder: true);

            await alerts.ReleaseAsync([change.Id, lockAlert.Id], Now.AddMinutes(2), CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var released = await check.OwnerNotificationEvents.AsNoTracking().SingleAsync(row => row.Id == change.Id);
        released.ReportedUtc.ShouldBeNull();
        released.ResolvedUtc.ShouldBeNull();
        released.DueUtc.ShouldBe(Now.AddMinutes(2));
        var untouched = await check.OwnerNotificationEvents.AsNoTracking().SingleAsync(row => row.Id == lockAlert.Id);
        untouched.DueUtc.ShouldBe(Now);
    }

    [Test]
    public async Task The_sign_in_log_is_read_since_a_moment_and_by_id()
    {
        var old = LogRow(Now.AddHours(-7));
        var recent = LogRow(Now.AddMinutes(-5));
        await using (var context = TestDatabase.CreateContext())
        {
            context.SignInEvents.AddRange(old, recent);
            await context.SaveChangesAsync();
        }

        await using var read = TestDatabase.CreateContext();
        var signIns = new SignInEventRepository(read);

        (await signIns.ListSinceAsync(Now.AddHours(-6), CancellationToken.None)).Select(row => row.Id).ShouldBe([recent.Id]);
        (await signIns.ListByIdsAsync([old.Id, Guid.NewGuid()], CancellationToken.None)).Select(row => row.Id).ShouldBe([old.Id]);
    }

    private static OwnerNotificationEvent Alert(string key) => new()
    {
        Id = Guid.NewGuid(),
        Kind = OwnerNotificationKind.Security,
        SubjectKey = key,
        ConditionSinceUtc = Now.AddMinutes(-1),
        DueUtc = Now,
    };

    private static SignInEvent LogRow(DateTime occurredUtc) => new()
    {
        Id = Guid.NewGuid(),
        OccurredUtc = occurredUtc,
        Kind = SignInEventKind.SignIn,
        Outcome = SignInEventOutcome.Succeeded,
        Method = OwnerAuthMethod.Passkey,
        Ip = "203.0.113.7",
        DevicePlatform = DevicePlatform.IPhone,
        DeviceBrowser = DeviceBrowser.Safari,
    };
}
