// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class ListSourceAccountsQueryHandlerTests
{
    [Test]
    public async Task Every_kind_is_listed_with_its_effective_mode_and_whether_it_may_use_ai()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var mail = new SourceAccount { Id = Guid.NewGuid(), Kind = SourceKind.Imap, DisplayName = "A", Folder = "INBOX" };
        var slack = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "B",
            Host = "example.slack.com", UserName = "anna", ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = false,
        };
        await repository.AddAsync(mail, CancellationToken.None);
        await repository.AddAsync(slack, CancellationToken.None);

        var summaries = await new ListSourceAccountsQueryHandler(repository).Handle(new ListSourceAccountsQuery(), CancellationToken.None);

        var mailSummary = summaries.Single(summary => summary.Id == mail.Id);
        mailSummary.Kind.ShouldBe(SourceKind.Imap);
        mailSummary.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        mailSummary.AiAllowed.ShouldBeTrue();
        mailSummary.NotifyPreviewEnabled.ShouldBeTrue();
        var slackSummary = summaries.Single(summary => summary.Id == slack.Id);
        slackSummary.Kind.ShouldBe(SourceKind.Slack);
        slackSummary.AuthKind.ShouldBe(SourceAuthKind.SlackUserToken);
        slackSummary.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        slackSummary.Host.ShouldBe("example.slack.com");
        slackSummary.Folder.ShouldBeEmpty();
        slackSummary.NotifyPreviewEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task The_open_link_state_is_listed_for_a_microsoft_mailbox_only()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var microsoft = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Hotmail",
            Folder = "INBOX", MailOpenLinkState = MailOpenLinkState.Enabled,
        };
        var renewal = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, DisplayName = "Work",
            Folder = "INBOX", MailOpenLinkState = MailOpenLinkState.NeedsRenewal,
        };
        var password = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "Other",
            Folder = "INBOX", MailOpenLinkState = MailOpenLinkState.Enabled,
        };
        await repository.AddAsync(microsoft, CancellationToken.None);
        await repository.AddAsync(renewal, CancellationToken.None);
        await repository.AddAsync(password, CancellationToken.None);

        var summaries = await new ListSourceAccountsQueryHandler(repository).Handle(new ListSourceAccountsQuery(), CancellationToken.None);

        summaries.Single(summary => summary.Id == microsoft.Id).MailOpenLinkState.ShouldBe(MailOpenLinkState.Enabled);
        summaries.Single(summary => summary.Id == renewal.Id).MailOpenLinkState.ShouldBe(MailOpenLinkState.NeedsRenewal);
        summaries.Single(summary => summary.Id == password.Id).MailOpenLinkState.ShouldBe(MailOpenLinkState.NotSetUp);
    }
}
