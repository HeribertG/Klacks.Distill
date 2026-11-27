// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class SourceAccountPasswordRepositoryTests
{
    private const string OldSecret = "protected-old";
    private const string NewSecret = "protected-new";
    private const string PreviousError = "AuthenticationException";
    private const long UidValidity = 7;
    private const long LastSeenUid = 42;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_new_password_secret_replaces_only_the_secret_of_a_password_account()
    {
        var id = Guid.NewGuid();
        await SeedAsync(NewAccount(id, SourceAuthKind.Password, needsSignIn: false));

        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).SavePasswordSecretAsync(id, NewSecret, CancellationToken.None)).ShouldBeTrue();
        }

        var stored = await ReadAsync(id);
        stored.ProtectedSecret.ShouldBe(NewSecret);
        stored.LastError.ShouldBe(PreviousError);
        stored.UidValidity.ShouldBe(UidValidity);
        stored.LastSeenUid.ShouldBe(LastSeenUid);
        stored.LastSyncUtc.ShouldBe(Now);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.IsEnabled.ShouldBeTrue();
        stored.Host.ShouldBe("imap.example.org");
        stored.UserName.ShouldBe("me@example.org");
    }

    [Test]
    public async Task A_microsoft_account_and_an_unknown_account_are_left_alone()
    {
        var microsoftId = Guid.NewGuid();
        await SeedAsync(NewAccount(microsoftId, SourceAuthKind.MicrosoftOAuth, needsSignIn: true));

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SourceAccountRepository(context);
            (await repository.SavePasswordSecretAsync(microsoftId, NewSecret, CancellationToken.None)).ShouldBeFalse();
            (await repository.SavePasswordSecretAsync(Guid.NewGuid(), NewSecret, CancellationToken.None)).ShouldBeFalse();
        }

        var stored = await ReadAsync(microsoftId);
        stored.ProtectedSecret.ShouldBe(OldSecret);
        stored.NeedsSignIn.ShouldBeTrue();
    }

    private static async Task SeedAsync(SourceAccount account)
    {
        await using var context = TestDatabase.CreateContext();
        await new SourceAccountRepository(context).AddAsync(account, CancellationToken.None);
    }

    private static async Task<SourceAccount> ReadAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == id);
    }

    private static SourceAccount NewAccount(Guid id, SourceAuthKind authKind, bool needsSignIn) => new()
    {
        Id = id, Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Private", Host = "imap.example.org", Port = 993, UseSsl = true,
        UserName = "me@example.org", ProtectedSecret = OldSecret, Folder = "INBOX", UidValidity = UidValidity, LastSeenUid = LastSeenUid,
        IsEnabled = true, NeedsSignIn = needsSignIn, LastError = PreviousError, LastSyncUtc = Now, CreatedUtc = Now,
    };
}
