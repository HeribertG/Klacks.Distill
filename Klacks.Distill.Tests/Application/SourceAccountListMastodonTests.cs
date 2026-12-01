// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class SourceAccountListMastodonTests
{
    private const string Secret = "SECRET-TOKEN-MARKER";

    [TestCase(SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.NotifyOnly)]
    public async Task The_list_shows_a_mastodon_account_with_kind_authkind_effective_mode_and_ai_allowed_and_no_secret(SourceProcessingMode stored)
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "Mastodon",
            Host = "social.example", Port = 443, UseSsl = true, UserName = "owner@social.example", ProtectedSecret = Secret,
            ExternalUserId = "109876543210987654", ProcessingMode = stored, IsEnabled = true,
        };
        await repository.AddAsync(account, CancellationToken.None);

        var summaries = await new ListSourceAccountsQueryHandler(repository).Handle(new ListSourceAccountsQuery(), CancellationToken.None);

        var summary = summaries.Single();
        summary.Kind.ShouldBe(SourceKind.Mastodon);
        summary.AuthKind.ShouldBe(SourceAuthKind.MastodonToken);
        summary.ProcessingMode.ShouldBe(stored);
        summary.AiAllowed.ShouldBeTrue();
        summary.Host.ShouldBe("social.example");
        summary.UserName.ShouldBe("owner@social.example");
        summary.Folder.ShouldBeEmpty();
        summary.ToString().ShouldNotContain(Secret);
    }
}
