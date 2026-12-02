// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class ChangePasswordHackerNewsTests
{
    [Test]
    public async Task Setting_a_password_on_a_hacker_news_account_is_not_a_password_account()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile, DisplayName = "owner",
            Host = string.Empty, UserName = "owner", ProtectedSecret = string.Empty, Folder = string.Empty, ExternalUserId = "owner",
            IsEnabled = true,
        };
        await repository.AddHackerNewsAsync(account, CancellationToken.None);
        var handler = new ChangeSourceAccountPasswordCommandHandler(
            repository, new DataProtectionSecretProtector(new EphemeralDataProtectionProvider()));

        var result = await handler.Handle(new ChangeSourceAccountPasswordCommand(account.Id, "new-password"), CancellationToken.None);

        result.ShouldBe(ChangeSourceAccountPasswordResult.NotPasswordAccount);
        repository.Read(account.Id).ProtectedSecret.ShouldBeEmpty();
    }
}
