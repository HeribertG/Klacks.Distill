// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The note list names the service from the table at read time only for a Verified mail (the name is the service label); a forged
/// mail, an ordinary mail and a key the table no longer has get none (the warning note carries the name in its own fixed text).
/// </summary>
[TestFixture]
public class ListNotesQueryHandlerServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Verified, "GitHub")]
    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Failed, null)]
    [TestCase(KnownServices.LinkedInKey, ServiceAuthenticity.Verified, "LinkedIn")]
    [TestCase(KnownServices.RedditKey, ServiceAuthenticity.Failed, null)]
    [TestCase("retired", ServiceAuthenticity.Verified, null)]
    [TestCase(null, null, null)]
    public async Task The_service_name_comes_from_the_table(string? key, ServiceAuthenticity? authenticity, string? name)
    {
        var repository = Substitute.For<IMessageRepository>();
        var note = new NoteListItem(
            Guid.NewGuid(), Guid.NewGuid(), "Mail", MessagePlatform.Mail, "Sender", "sender@example.org", "Subject", Now, "Topic", "Gist",
            null, null, 3, NoteKind.Notification, "Reason", NoteGistKind.Summary, ServiceKey: key, ServiceAuthenticity: authenticity);
        repository.ListNotesAsync(Arg.Any<NoteListFilter>(), Arg.Any<CancellationToken>(), Arg.Any<DateTime?>())
            .Returns(new PagedList<NoteListItem>([note], 1, 1, 1));
        repository.ListLinkSourcesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>(), Arg.Any<DateTime?>())
            .Returns(new Dictionary<Guid, NoteLinkSource>());
        var handler = new ListNotesQueryHandler(
            repository, new NoteLinkResolver([]), TimeProvider.System, Options.Create(new DistillOptions { NotePurgeEnabled = false }));

        var page = await handler.Handle(new ListNotesQuery(new NoteListFilter()), CancellationToken.None);

        page.Items.Single().ServiceName.ShouldBe(name);
        page.Items.Single().ServiceKey.ShouldBe(key);
        page.Items.Single().ServiceAuthenticity.ShouldBe(authenticity);
    }
}
