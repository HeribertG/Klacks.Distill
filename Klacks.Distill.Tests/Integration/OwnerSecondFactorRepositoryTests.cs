// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The second factor against the guarded test database: a time step and a recovery code are accepted once also under parallel use,
/// only hashes of recovery codes reach the table, enabling revokes every other session and replaces the codes, disabling clears the
/// columns and the codes, the database refuses a half-set authenticator, and removing the owner (as <c>reset-password.ps1</c> does)
/// removes its recovery codes.
/// </summary>
[TestFixture]
public class OwnerSecondFactorRepositoryTests
{
    private const int Parallel = 10;

    private static readonly DateTime Now = new(2026, 12, 5, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await TestDatabase.RemoveOwnerAsync();
        await using var context = TestDatabase.CreateContext();
        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = new AspNetOwnerPasswordHasher().Hash("repository-test-password-1"),
            CreatedUtc = Now,
            PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await TestDatabase.RemoveOwnerAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task A_time_step_is_accepted_once_and_never_an_older_one()
    {
        await EnableAsync(10, []);

        var answers = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(async _ =>
        {
            await using var context = TestDatabase.CreateContext();
            return await new OwnerSecondFactorRepository(context).TryAcceptTotpStepAsync(11, CancellationToken.None);
        }));

        answers.Count(accepted => accepted).ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var repository = new OwnerSecondFactorRepository(check);
        (await repository.TryAcceptTotpStepAsync(10, CancellationToken.None)).ShouldBeFalse();
        (await repository.TryAcceptTotpStepAsync(12, CancellationToken.None)).ShouldBeTrue();
    }

    [Test]
    public async Task Without_an_authenticator_no_step_is_accepted()
    {
        await using var context = TestDatabase.CreateContext();

        (await new OwnerSecondFactorRepository(context).TryAcceptTotpStepAsync(1, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task A_recovery_code_is_used_once_under_parallel_use_and_only_its_hash_is_stored()
    {
        var hasher = new AspNetOwnerPasswordHasher();
        var plain = RecoveryCodes.Generate();
        var rows = plain.Select(code => NewCode(hasher.Hash(RecoveryCodes.Normalize(code)!))).ToList();
        await EnableAsync(1, rows);

        var answers = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(async _ =>
        {
            await using var context = TestDatabase.CreateContext();
            return await new OwnerSecondFactorRepository(context).TryUseRecoveryCodeAsync(rows[0].Id, Now, CancellationToken.None);
        }));

        answers.Count(used => used).ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await new OwnerSecondFactorRepository(check).ListUnusedRecoveryCodesAsync(CancellationToken.None)).Count.ShouldBe(plain.Count - 1);
        var stored = await check.Database.SqlQueryRaw<string>("SELECT code_hash AS \"Value\" FROM owner_recovery_code").ToListAsync();
        foreach (var code in plain)
        {
            stored.ShouldNotContain(hash => hash.Contains(RecoveryCodes.Normalize(code)!, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Test]
    public async Task Enabling_revokes_every_other_session_and_replaces_the_codes_and_disabling_clears_everything()
    {
        await EnableAsync(1, [NewCode("first-set")]);
        var kept = await AddSessionAsync();
        var other = await AddSessionAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new OwnerSecondFactorRepository(context).EnableTotpAsync(
                "protected-secret", 2, Now, [NewCode("second-set")], kept, CancellationToken.None)).ShouldBeTrue();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await context.OwnerSessions.SingleAsync(row => row.Id == kept)).RevokedUtc.ShouldBeNull();
            (await context.OwnerSessions.SingleAsync(row => row.Id == other)).RevokedUtc.ShouldBe(Now);
            (await context.OwnerRecoveryCodes.Select(row => row.CodeHash).ToListAsync()).ShouldBe(["second-set"]);
            (await new OwnerSecondFactorRepository(context).DisableTotpAsync(Now, kept, CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        var owner = await check.OwnerAccounts.SingleAsync();
        owner.HasTotp.ShouldBeFalse();
        owner.TotpLastStep.ShouldBeNull();
        (await check.OwnerRecoveryCodes.CountAsync()).ShouldBe(0);
        (await new OwnerSecondFactorRepository(check).ReplaceRecoveryCodesAsync([NewCode("x")], true, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task The_database_refuses_an_authenticator_without_its_enrolment_time()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync("UPDATE owner_account SET protected_totp_secret = 'x'"));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Test]
    public async Task Removing_the_owner_removes_its_recovery_codes()
    {
        await EnableAsync(1, [NewCode("a"), NewCode("b")]);

        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync("DELETE FROM owner_account");

        (await context.OwnerRecoveryCodes.CountAsync()).ShouldBe(0);
    }

    private static OwnerRecoveryCode NewCode(string hash) =>
        new() { Id = Guid.NewGuid(), OwnerId = SingleRowIds.OwnerAccount, CodeHash = hash, CreatedUtc = Now };

    private static async Task EnableAsync(long step, IReadOnlyList<OwnerRecoveryCode> codes)
    {
        await using var context = TestDatabase.CreateContext();
        (await new OwnerSecondFactorRepository(context).EnableTotpAsync("protected-secret", step, Now, codes, Guid.Empty, CancellationToken.None))
            .ShouldBeTrue();
    }

    private static async Task<Guid> AddSessionAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = Klacks.Distill.Api.Application.Services.OwnerSessionTokens.New().Hash,
            AuthMethod = OwnerAuthMethod.Password,
            CreatedUtc = Now.AddMinutes(-1),
            LastSeenUtc = Now.AddMinutes(-1),
            AuthenticatedUtc = Now.AddMinutes(-1),
            IdleExpiresUtc = Now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = Now.AddDays(OwnerSessionDefaults.AbsoluteDays),
        };
        context.OwnerSessions.Add(session);
        await context.SaveChangesAsync();
        return session.Id;
    }
}
