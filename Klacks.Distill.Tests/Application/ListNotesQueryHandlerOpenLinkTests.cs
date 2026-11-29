// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The note list takes the open link of every note from <see cref="NoteLinkResolver.LinkFor"/> alone, so a rule added there reaches
/// the list without a second code path.
/// </summary>
[TestFixture]
public class ListNotesQueryHandlerOpenLinkTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task The_list_carries_the_kind_the_way_and_the_address_the_resolver_decided()
    {
        var direct = await ListOneAsync(NoteOpenLink.Direct(NoteOpenLinkKind.Search, "https://mail.google.com/mail/u/?authuser=x"));
        var onRequest = await ListOneAsync(NoteOpenLink.OnRequest());

        direct.OpenUrl.ShouldBe("https://mail.google.com/mail/u/?authuser=x");
        direct.OpenLinkKind.ShouldBe(NoteOpenLinkKind.Search);
        direct.OpenVia.ShouldBe(NoteOpenVia.Direct);
        onRequest.OpenUrl.ShouldBeNull();
        onRequest.OpenLinkKind.ShouldBe(NoteOpenLinkKind.Exact);
        onRequest.OpenVia.ShouldBe(NoteOpenVia.OnRequest);
    }

    [Test]
    public async Task A_note_the_resolver_refuses_offers_no_open_action_of_any_kind()
    {
        var item = await ListOneAsync(null);

        item.OpenUrl.ShouldBeNull();
        item.OpenLinkKind.ShouldBeNull();
        item.OpenVia.ShouldBeNull();
    }

    [Test]
    public async Task A_note_without_a_link_source_offers_no_open_action()
    {
        var builder = Substitute.For<INoteLinkBuilder>();
        builder.Kind.Returns(SourceKind.Imap);
        builder.Link(Arg.Any<NoteLinkSource>()).Returns(NoteOpenLink.OnRequest());
        var note = Item();
        var repository = Substitute.For<IMessageRepository>();
        repository.ListNotesAsync(Arg.Any<NoteListFilter>(), Arg.Any<CancellationToken>())
            .Returns(new PagedList<NoteListItem>([note], 1, 1, 1));
        repository.ListLinkSourcesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, NoteLinkSource>());

        var page = await Handler(repository, builder).Handle(new ListNotesQuery(new NoteListFilter()), CancellationToken.None);

        page.Items.Single().OpenLinkKind.ShouldBeNull();
        page.Items.Single().OpenVia.ShouldBeNull();
    }

    private static async Task<NoteListItem> ListOneAsync(NoteOpenLink? decided)
    {
        var builder = Substitute.For<INoteLinkBuilder>();
        builder.Kind.Returns(SourceKind.Imap);
        builder.Link(Arg.Any<NoteLinkSource>()).Returns(decided);
        var note = Item();
        var repository = Substitute.For<IMessageRepository>();
        repository.ListNotesAsync(Arg.Any<NoteListFilter>(), Arg.Any<CancellationToken>())
            .Returns(new PagedList<NoteListItem>([note], 1, 1, 1));
        repository.ListLinkSourcesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, NoteLinkSource> { [note.MessageRefId] = new(SourceKind.Imap, null, "7:42", null) });

        var page = await Handler(repository, builder).Handle(new ListNotesQuery(new NoteListFilter()), CancellationToken.None);

        return page.Items.Single();
    }

    private static ListNotesQueryHandler Handler(IMessageRepository repository, INoteLinkBuilder builder) => new(
        repository, new NoteLinkResolver([builder]), TimeProvider.System,
        Options.Create(new DistillOptions { NotePurgeEnabled = false }));

    private static NoteListItem Item() => new(
        Guid.NewGuid(), Guid.NewGuid(), "Mail", MessagePlatform.Mail, "Sender", "sender@example.org", "Subject", Now, "Topic", "Gist",
        null, null, 3, NoteKind.Notification, "Reason", NoteGistKind.Summary);
}
