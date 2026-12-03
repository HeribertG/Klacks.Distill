// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The MCP tokens, the settings row and the call log against the test database: a lookup by hash finds only a token that is neither
/// revoked nor expired, a token whose expiry equals the moment is expired for the lookup, the limit and the domain rule alike, a hash is
/// unique, a new token is added only below the limit of active ones (also when a second creation runs at the same moment), the
/// revocation, the single settings row and its default (off), what
/// the database itself refuses (a label that is empty or too long, an expiry before the creation, a second settings row, an unknown
/// method), and that a deleted token leaves its call log rows behind without a token.
/// The last use is written only when it is missing or older than the write interval.
/// </summary>
[TestFixture]
public class McpTokenStorageTests
{
    private const string CheckViolation = "23514";
    private const string UniqueViolation = "23505";
    private const string FirstHash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string SecondHash = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";
    private const string ThirdHash = "aaaaaaaaaaaaaaaabbbbbbbbbbbbbbbbccccccccccccccccdddddddddddddddd";
    private const string Suffix = "wxyz";
    private const string Label = "Claude on my laptop";
    private const int LabelTooLong = FieldLimits.McpLabelLength + 1;
    private const int SecondRowId = 2;
    private const int UnknownMethod = 99;
    private const int LifetimeDays = 90;

    private static readonly DateTime Now = new(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan CompetitorHeadStart = TimeSpan.FromMilliseconds(500);

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await EnsureOwnerAsync();
    }

    [Test]
    public async Task A_stored_token_is_found_by_its_hash_while_it_is_active()
    {
        var token = await AddAsync(FirstHash);

        await using var context = TestDatabase.CreateContext();
        var found = await new McpTokenRepository(context).FindActiveByHashAsync(FirstHash, Now, CancellationToken.None);

        found.ShouldNotBeNull();
        found.Id.ShouldBe(token.Id);
        found.Label.ShouldBe(Label);
        found.DisplaySuffix.ShouldBe(Suffix);
    }

    [Test]
    public async Task The_last_use_is_written_only_when_it_is_missing_or_older_than_the_threshold()
    {
        var token = await AddAsync(FirstHash);
        var later = Now.AddSeconds(McpDefaults.LastUsedWriteIntervalSeconds / 2);
        var muchLater = Now.AddSeconds(McpDefaults.LastUsedWriteIntervalSeconds + 1);

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new McpTokenRepository(context);
            await repository.TouchLastUsedAsync(token.Id, Now, Now.AddSeconds(-McpDefaults.LastUsedWriteIntervalSeconds), CancellationToken.None);
            await repository.TouchLastUsedAsync(token.Id, later, later.AddSeconds(-McpDefaults.LastUsedWriteIntervalSeconds), CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await context.McpAccessTokens.AsNoTracking().SingleAsync(row => row.Id == token.Id)).LastUsedUtc.ShouldBe(Now);
            await new McpTokenRepository(context).TouchLastUsedAsync(
                token.Id, muchLater, muchLater.AddSeconds(-McpDefaults.LastUsedWriteIntervalSeconds), CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.McpAccessTokens.AsNoTracking().SingleAsync(row => row.Id == token.Id)).LastUsedUtc.ShouldBe(muchLater);
    }

    [Test]
    public async Task An_unknown_hash_is_not_found()
    {
        await AddAsync(FirstHash);

        await using var context = TestDatabase.CreateContext();

        (await new McpTokenRepository(context).FindActiveByHashAsync(SecondHash, Now, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_token_whose_expiry_is_now_is_expired_for_the_lookup_the_limit_and_the_domain_rule()
    {
        var token = await AddAsync(FirstHash);
        var atExpiry = token.ExpiresUtc;

        await using var context = TestDatabase.CreateContext();
        var repository = new McpTokenRepository(context);

        token.StateAt(atExpiry).ShouldBe(McpTokenState.Expired);
        McpAccessToken.ActiveAt(atExpiry).Compile()(token).ShouldBeFalse();
        (await repository.FindActiveByHashAsync(FirstHash, atExpiry, CancellationToken.None)).ShouldBeNull();
        (await repository.AddWithinLimitAsync(NewToken(SecondHash, atExpiry), 1, atExpiry, CancellationToken.None)).ShouldBeTrue();
        token.StateAt(atExpiry.AddSeconds(-1)).ShouldBe(McpTokenState.Active);
        (await repository.FindActiveByHashAsync(FirstHash, atExpiry.AddSeconds(-1), CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task A_new_token_is_refused_once_the_limit_of_active_tokens_is_reached()
    {
        await AddAsync(FirstHash);

        await using var context = TestDatabase.CreateContext();
        var repository = new McpTokenRepository(context);

        (await repository.AddWithinLimitAsync(NewToken(SecondHash, Now), 1, Now, CancellationToken.None)).ShouldBeFalse();
        (await context.McpAccessTokens.AsNoTracking().CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_second_creation_at_the_same_moment_waits_for_the_first_and_cannot_pass_the_limit()
    {
        const int maxActive = 2;
        await AddAsync(FirstHash);
        Task<bool>? competing = null;
        var interceptor = new AfterFirstCountInterceptor(async () =>
        {
            competing = Task.Run(async () =>
            {
                await using var other = TestDatabase.CreateContext();
                return await new McpTokenRepository(other).AddWithinLimitAsync(NewToken(ThirdHash, Now), maxActive, Now, CancellationToken.None);
            });
            await Task.Delay(CompetitorHeadStart);
        });

        bool first;
        await using (var context = new DistillDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(interceptor).Options))
        {
            first = await new McpTokenRepository(context).AddWithinLimitAsync(NewToken(SecondHash, Now), maxActive, Now, CancellationToken.None);
        }

        interceptor.Fired.ShouldBeTrue();
        first.ShouldBeTrue();
        (await competing!).ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.McpAccessTokens.AsNoTracking().CountAsync()).ShouldBe(maxActive);
    }

    [Test]
    public async Task A_revoked_token_is_not_found_and_does_not_count_against_the_limit_but_stays_listed()
    {
        var token = await AddAsync(FirstHash);
        await AddAsync(SecondHash);

        await using var context = TestDatabase.CreateContext();
        var repository = new McpTokenRepository(context);
        (await repository.RevokeAsync(token.Id, Now.AddHours(1), CancellationToken.None)).ShouldBeTrue();

        (await repository.FindActiveByHashAsync(FirstHash, Now, CancellationToken.None)).ShouldBeNull();
        (await repository.AddWithinLimitAsync(NewToken(ThirdHash, Now), 2, Now, CancellationToken.None)).ShouldBeTrue();
        (await repository.ListAsync(CancellationToken.None)).Count.ShouldBe(3);
    }

    [Test]
    public async Task A_second_revocation_keeps_the_first_time_and_an_unknown_id_reports_false()
    {
        var token = await AddAsync(FirstHash);
        var firstTime = Now.AddHours(1);

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new McpTokenRepository(context);
            (await repository.RevokeAsync(token.Id, firstTime, CancellationToken.None)).ShouldBeTrue();
            (await repository.RevokeAsync(token.Id, Now.AddHours(2), CancellationToken.None)).ShouldBeTrue();
            (await repository.RevokeAsync(Guid.NewGuid(), Now, CancellationToken.None)).ShouldBeFalse();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.McpAccessTokens.AsNoTracking().SingleAsync()).RevokedUtc.ShouldBe(firstTime);
    }

    [Test]
    public async Task The_list_is_newest_first()
    {
        await AddAsync(FirstHash, Now);
        await AddAsync(SecondHash, Now.AddMinutes(5));

        await using var context = TestDatabase.CreateContext();
        var listed = await new McpTokenRepository(context).ListAsync(CancellationToken.None);

        listed.Select(token => token.TokenHash).ShouldBe([SecondHash, FirstHash]);
    }

    [Test]
    public async Task The_database_refuses_a_second_token_with_the_same_hash()
    {
        await AddAsync(FirstHash);

        var exception = await Should.ThrowAsync<DbUpdateException>(() => AddAsync(FirstHash));

        ((PostgresException)exception.InnerException!).SqlState.ShouldBe(UniqueViolation);
    }

    [Test]
    public async Task The_database_refuses_an_empty_label()
    {
        var exception = await Should.ThrowAsync<DbUpdateException>(() => AddAsync(FirstHash, label: string.Empty));

        ((PostgresException)exception.InnerException!).SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task The_database_refuses_a_label_longer_than_the_limit()
    {
        var exception = await Should.ThrowAsync<DbUpdateException>(() => AddAsync(FirstHash, label: new string('a', LabelTooLong)));

        exception.InnerException.ShouldBeAssignableTo<PostgresException>();
    }

    [Test]
    public async Task The_database_refuses_an_expiry_that_is_not_after_the_creation()
    {
        var exception = await Should.ThrowAsync<DbUpdateException>(() => AddAsync(FirstHash, lifetimeDays: 0));

        ((PostgresException)exception.InnerException!).SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task Nothing_is_stored_for_the_main_switch_before_the_first_save_and_that_means_off()
    {
        await using var context = TestDatabase.CreateContext();
        (await context.McpSettings.AsNoTracking().AnyAsync()).ShouldBeFalse();
        (await new McpSettingsRepository(context).IsEnabledAsync(CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task The_main_switch_is_saved_and_read_back_and_a_second_save_replaces_it()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new McpSettingsRepository(context).SetEnabledAsync(true, Now, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await new McpSettingsRepository(context).IsEnabledAsync(CancellationToken.None)).ShouldBeTrue();
            await new McpSettingsRepository(context).SetEnabledAsync(false, Now.AddHours(1), CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var row = await check.McpSettings.AsNoTracking().SingleAsync();
        row.Id.ShouldBe(SingleRowIds.McpSetting);
        row.Enabled.ShouldBeFalse();
        row.UpdatedUtc.ShouldBe(Now.AddHours(1));
    }

    [Test]
    public async Task The_database_refuses_a_second_settings_row()
    {
        await using var context = TestDatabase.CreateContext();
        context.McpSettings.Add(new McpSetting { Id = SecondRowId, Enabled = true, UpdatedUtc = Now });

        var exception = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());

        ((PostgresException)exception.InnerException!).SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task The_database_refuses_an_unknown_call_method()
    {
        await using var context = TestDatabase.CreateContext();
        context.McpCallLog.Add(Entry(null, (McpCallMethod)UnknownMethod));

        var exception = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());

        ((PostgresException)exception.InnerException!).SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task Deleting_a_token_keeps_its_call_log_rows_without_the_token()
    {
        var token = await AddAsync(FirstHash);
        await using (var context = TestDatabase.CreateContext())
        {
            await new McpCallLogRepository(context).AddAsync(Entry(token.Id, McpCallMethod.ToolsCall), CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await context.McpAccessTokens.Where(row => row.Id == token.Id).ExecuteDeleteAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.McpCallLog.AsNoTracking().SingleAsync()).TokenId.ShouldBeNull();
    }

    private static McpCallLogEntry Entry(Guid? tokenId, McpCallMethod method) => new()
    {
        Id = Guid.NewGuid(), OccurredUtc = Now, TokenId = tokenId, Method = method, Outcome = McpCallOutcome.Ok, ProtocolEra = McpProtocolEra.Modern,
    };

    private static async Task<McpAccessToken> AddAsync(string hash, DateTime? createdUtc = null, string label = Label, int lifetimeDays = LifetimeDays)
    {
        var token = NewToken(hash, createdUtc ?? Now, label, lifetimeDays);
        await using var context = TestDatabase.CreateContext();
        (await new McpTokenRepository(context).AddWithinLimitAsync(token, int.MaxValue, token.CreatedUtc, CancellationToken.None)).ShouldBeTrue();
        return token;
    }

    private static McpAccessToken NewToken(string hash, DateTime created, string label = Label, int lifetimeDays = LifetimeDays) =>
        new McpAccessToken
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Label = label,
            TokenHash = hash,
            DisplaySuffix = Suffix,
            Kind = McpTokenKind.Personal,
            AccessMode = McpAccessMode.Read,
            Masking = McpMasking.Masked,
            CreatedUtc = created,
            ExpiresUtc = created.AddDays(lifetimeDays),
        };

    private static async Task EnsureOwnerAsync()
    {
        await using var context = TestDatabase.CreateContext();
        if (await context.OwnerAccounts.AnyAsync())
        {
            return;
        }

        context.OwnerAccounts.Add(new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount, PasswordHash = "hash", SecurityStamp = "stamp", CreatedUtc = Now, PasswordChangedUtc = Now,
        });
        await context.SaveChangesAsync();
    }
}
