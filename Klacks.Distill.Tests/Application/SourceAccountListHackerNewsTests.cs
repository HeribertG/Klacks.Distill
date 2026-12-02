// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class SourceAccountListHackerNewsTests
{
    [Test]
    public async Task The_list_shows_kind_hacker_news_auth_kind_public_profile_an_empty_host_and_no_secret()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile, DisplayName = "owner",
            Host = string.Empty, Port = 0, UseSsl = false, UserName = "owner", ProtectedSecret = string.Empty, Folder = string.Empty,
            ExternalUserId = "owner", ProcessingMode = SourceProcessingMode.Distill, IsEnabled = true,
        };
        (await repository.AddHackerNewsAsync(account, CancellationToken.None)).ShouldBeTrue();

        var summaries = await new ListSourceAccountsQueryHandler(repository).Handle(new ListSourceAccountsQuery(), CancellationToken.None);

        var summary = summaries.Single();
        summary.Kind.ShouldBe(SourceKind.HackerNews);
        summary.AuthKind.ShouldBe(SourceAuthKind.PublicProfile);
        summary.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        summary.AiAllowed.ShouldBeTrue();
        summary.NeedsSignIn.ShouldBeFalse();
        summary.Host.ShouldBeEmpty();
        summary.UserName.ShouldBe("owner");
        summary.Folder.ShouldBeEmpty();
    }
}
