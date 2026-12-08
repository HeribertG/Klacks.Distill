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
        var item = await ListOneAsync(key, authenticity, new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.ServiceName.ShouldBe(name);
        item.ServiceKey.ShouldBe(key);
        item.ServiceAuthenticity.ShouldBe(authenticity);
    }

    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Verified, KnownServices.GitHubEntryUrl)]
    [TestCase(KnownServices.LinkedInKey, ServiceAuthenticity.Verified, KnownServices.LinkedInEntryUrl)]
    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Failed, null)]
    [TestCase(KnownServices.RedditKey, ServiceAuthenticity.Failed, null)]
    [TestCase("retired", ServiceAuthenticity.Verified, null)]
    [TestCase(KnownServices.GitHubKey, null, null)]
    [TestCase(null, null, null)]
    public async Task The_service_entry_url_comes_from_the_table_for_a_verified_mail_only(
        string? key, ServiceAuthenticity? authenticity, string? entryUrl)
    {
        var item = await ListOneAsync(key, authenticity, new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.ServiceEntryUrl.ShouldBe(entryUrl);
    }

    [Test]
    public async Task A_verified_service_mail_keeps_the_link_to_the_mail_next_to_the_entry_url()
    {
        const string mailLink = "https://mail.google.com/mail/u/?authuser=x";
        var builder = Substitute.For<INoteLinkBuilder>();
        builder.Kind.Returns(SourceKind.Imap);
        builder.Link(Arg.Any<NoteLinkSource>()).Returns(NoteOpenLink.Direct(NoteOpenLinkKind.Search, mailLink));
        var note = Note(KnownServices.GitHubKey, ServiceAuthenticity.Verified);
        var sources = new Dictionary<Guid, NoteLinkSource> { [note.MessageRefId] = new(SourceKind.Imap, null, "7:42", null) };

        var item = await ListAsync(note, new NoteLinkResolver([builder]), sources);

        item.ServiceEntryUrl.ShouldBe(KnownServices.GitHubEntryUrl);
        item.OpenUrl.ShouldBe(mailLink);
        item.OpenLinkKind.ShouldBe(NoteOpenLinkKind.Search);
        item.OpenVia.ShouldBe(NoteOpenVia.Direct);
    }

    [Test]
    public async Task The_string_form_shows_neither_the_open_url_nor_the_entry_url()
    {
        var note = Note(KnownServices.GitHubKey, ServiceAuthenticity.Verified);
        var item = await ListAsync(note, new NoteLinkResolver([]), new Dictionary<Guid, NoteLinkSource>());

        item.ServiceEntryUrl.ShouldNotBeNull();
        item.ToString().ShouldNotContain(item.ServiceEntryUrl);
    }

    private static Task<NoteListItem> ListOneAsync(
        string? key, ServiceAuthenticity? authenticity, NoteLinkResolver resolver, Dictionary<Guid, NoteLinkSource> sources) =>
        ListAsync(Note(key, authenticity), resolver, sources);

    private static async Task<NoteListItem> ListAsync(
        NoteListItem note, NoteLinkResolver resolver, Dictionary<Guid, NoteLinkSource> sources)
    {
        var repository = Substitute.For<IMessageRepository>();
        repository.ListNotesAsync(Arg.Any<NoteListFilter>(), Arg.Any<CancellationToken>(), Arg.Any<DateTime?>())
            .Returns(new PagedList<NoteListItem>([note], 1, 1, 1));
        repository.ListLinkSourcesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>(), Arg.Any<DateTime?>())
            .Returns(sources);
        var handler = new ListNotesQueryHandler(
            repository, resolver, TimeProvider.System, Options.Create(new DistillOptions { NotePurgeEnabled = false }));

        var page = await handler.Handle(new ListNotesQuery(new NoteListFilter()), CancellationToken.None);

        return page.Items.Single();
    }

    private static NoteListItem Note(string? key, ServiceAuthenticity? authenticity) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Mail", MessagePlatform.Mail, "Sender", "sender@example.org", "Subject", Now, "Topic", "Gist",
        null, null, 3, NoteKind.Notification, "Reason", NoteGistKind.Summary, ServiceKey: key, ServiceAuthenticity: authenticity);
}
