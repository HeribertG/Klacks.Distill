// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The owner sessions on the real database: only the hash of a session id is stored, a sign-in checked against the old password hash
/// adds nothing once a password change holds the owner row and commits, the sweep deletes only rows that ended before the cut-off, the
/// database refuses unknown device names and a hash that is not lower-case hex, and removing the owner removes its sessions. A session
/// restricted to the recovery way evicts only restricted sessions and is refused when every place is taken by an unrestricted one.
/// </summary>
[TestFixture]
public class OwnerSessionRepositoryTests
{
    private const string FirstHash = "password-hash-one";
    private const string SecondHash = "password-hash-two";
    private const string CheckViolation = "23514";
    private const int WaitForLockMilliseconds = 300;
    private const int UnknownDeviceValue = 99;

    private static readonly DateTime Now = new(2026, 12, 5, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = FirstHash, CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public Task TearDown() => TestDatabase.RemoveOwnerAsync();

    [Test]
    public async Task Only_the_hash_of_the_session_id_is_stored_and_it_finds_the_session()
    {
        var token = OwnerSessionTokens.New();
        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSessionRepository(context).AddAsync(NewSession(token.Hash, Now), FirstHash, OwnerSessionDefaults.MaxActive, null, CancellationToken.None))
                .ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        var raw = await check.Database.SqlQueryRaw<string>("SELECT token_hash AS \"Value\" FROM owner_session").SingleAsync();
        raw.ShouldBe(token.Hash);
        raw.ShouldNotContain(token.PlainToken);
        (await new OwnerSessionRepository(check).FindActiveByHashAsync(OwnerSessionTokens.Hash(token.PlainToken), Now, CancellationToken.None))
            .ShouldNotBeNull();
    }

    [Test]
    public async Task A_sign_in_checked_against_the_old_hash_adds_nothing_once_a_password_change_commits_first()
    {
        await using var changer = TestDatabase.CreateContext();
        await using var transaction = await changer.Database.BeginTransactionAsync();
        await changer.OwnerAccounts.ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.PasswordHash, SecondHash));

        await using var signer = TestDatabase.CreateContext();
        var adding = new OwnerSessionRepository(signer)
            .AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now), FirstHash, OwnerSessionDefaults.MaxActive, null, CancellationToken.None);
        await Task.Delay(WaitForLockMilliseconds);
        adding.IsCompleted.ShouldBeFalse();
        await transaction.CommitAsync();

        (await adding).ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_password_change_revokes_every_other_session_and_keeps_the_one_that_made_it()
    {
        var kept = NewSession(OwnerSessionTokens.New().Hash, Now);
        var other = NewSession(OwnerSessionTokens.New().Hash, Now);
        await AddAsync(kept);
        await AddAsync(other);

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerAccountRepository(context).SavePasswordAsync(SecondHash, Now, kept.Id, CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.SingleAsync(session => session.Id == kept.Id)).RevokedUtc.ShouldBeNull();
        (await check.OwnerSessions.SingleAsync(session => session.Id == other.Id)).RevokedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task The_sweep_deletes_only_sessions_that_ended_before_the_cutoff()
    {
        var cutoff = Now.AddDays(-OwnerSessionDefaults.RetentionDays);
        var revokedLongAgo = NewSession(OwnerSessionTokens.New().Hash, cutoff.AddDays(-1));
        revokedLongAgo.RevokedUtc = cutoff.AddDays(-1);
        var idleLongAgo = NewSession(OwnerSessionTokens.New().Hash, cutoff.AddDays(-OwnerSessionDefaults.AbsoluteDays));
        var revokedRecently = NewSession(OwnerSessionTokens.New().Hash, cutoff.AddDays(-1));
        revokedRecently.RevokedUtc = cutoff.AddDays(1);
        var active = NewSession(OwnerSessionTokens.New().Hash, Now);
        await InsertAsync(revokedLongAgo, idleLongAgo, revokedRecently, active);

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSessionRepository(context).DeleteEndedBeforeAsync(cutoff, CancellationToken.None)).ShouldBe(2);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.Select(session => session.Id).ToListAsync()).ShouldBe([revokedRecently.Id, active.Id], ignoreOrder: true);
    }

    [Test]
    public async Task Removing_the_owner_removes_its_sessions()
    {
        await AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now));

        await TestDatabase.RemoveOwnerAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(0);
    }

    [TestCase("device_platform")]
    [TestCase("device_browser")]
    [TestCase("auth_method")]
    public async Task The_database_refuses_a_value_outside_the_closed_vocabulary(string column)
    {
        await AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now));
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync($"UPDATE owner_session SET {column} = {UnknownDeviceValue}"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task The_database_refuses_a_token_hash_that_is_not_lower_case_hex()
    {
        await AddAsync(NewSession(OwnerSessionTokens.New().Hash, Now));
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync("UPDATE owner_session SET token_hash = upper(token_hash)"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task A_restricted_sign_in_evicts_only_restricted_sessions()
    {
        const int maxActive = 3;
        var owner = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-3));
        var stranger = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-1));
        stranger.RecoveryRestricted = true;
        var older = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-2));
        await InsertAsync(owner, stranger, older);
        var restricted = NewSession(OwnerSessionTokens.New().Hash, Now);
        restricted.RecoveryRestricted = true;

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSessionRepository(context).AddAsync(restricted, FirstHash, maxActive, null, CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.Where(session => session.RevokedUtc != null).Select(session => session.Id).ToListAsync()).ShouldBe([stranger.Id]);
    }

    [Test]
    public async Task A_restricted_sign_in_is_refused_when_every_place_is_taken_by_an_unrestricted_session()
    {
        const int maxActive = 2;
        var first = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-2));
        var second = NewSession(OwnerSessionTokens.New().Hash, Now.AddMinutes(-1));
        await InsertAsync(first, second);
        var restricted = NewSession(OwnerSessionTokens.New().Hash, Now);
        restricted.RecoveryRestricted = true;

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSessionRepository(context).AddAsync(restricted, FirstHash, maxActive, null, CancellationToken.None)).ShouldBeFalse();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerSessions.CountAsync()).ShouldBe(2);
        (await check.OwnerSessions.CountAsync(session => session.RevokedUtc != null)).ShouldBe(0);
    }

    private static OwnerSession NewSession(string tokenHash, DateTime created) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = SingleRowIds.OwnerAccount,
        TokenHash = tokenHash,
        AuthMethod = OwnerAuthMethod.Password,
        CreatedUtc = created,
        LastSeenUtc = created,
        AuthenticatedUtc = created,
        IdleExpiresUtc = created.AddHours(OwnerSessionDefaults.IdleHours),
        AbsoluteExpiresUtc = created.AddDays(OwnerSessionDefaults.AbsoluteDays),
        DevicePlatform = DevicePlatform.Windows,
        DeviceBrowser = DeviceBrowser.Edge,
    };

    private static async Task AddAsync(OwnerSession session)
    {
        await using var context = TestDatabase.CreateContext();
        (await new OwnerSessionRepository(context).AddAsync(session, FirstHash, OwnerSessionDefaults.MaxActive, null, CancellationToken.None))
            .ShouldBeTrue();
    }

    private static async Task InsertAsync(params OwnerSession[] sessions)
    {
        await using var context = TestDatabase.CreateContext();
        context.OwnerSessions.AddRange(sessions);
        await context.SaveChangesAsync();
    }
}
