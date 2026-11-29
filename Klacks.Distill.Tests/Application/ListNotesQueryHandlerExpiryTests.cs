// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The note list asks the repository to hide expired notes with the request's now exactly while the purge switch is on.
/// </summary>
[TestFixture]
public class ListNotesQueryHandlerExpiryTests
{
    private static readonly DateTime Now = new(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc);

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_handler_hides_expired_notes_only_while_the_purge_is_on(bool enabled)
    {
        var repository = Substitute.For<IMessageRepository>();
        repository.ListNotesAsync(Arg.Any<NoteListFilter>(), Arg.Any<CancellationToken>(), Arg.Any<DateTime?>())
            .Returns(new PagedList<NoteListItem>([], 0, 1, 20));
        repository.ListLinkSourcesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, NoteLinkSource>());
        var handler = new ListNotesQueryHandler(
            repository, new NoteLinkResolver([]), new ManualTimeProvider(new DateTimeOffset(Now)),
            Options.Create(new DistillOptions { NotePurgeEnabled = enabled }));
        var filter = new NoteListFilter();

        await handler.Handle(new ListNotesQuery(filter), CancellationToken.None);

        await repository.Received(1).ListNotesAsync(filter, Arg.Any<CancellationToken>(), enabled ? Now : (DateTime?)null);
    }
}
