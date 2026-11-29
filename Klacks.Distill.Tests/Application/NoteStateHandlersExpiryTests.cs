// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The tab counts and "mark all shown done" ask the repository to leave out expired notes exactly while the purge switch is on, as
/// the list does, so the digest of the counts is the digest the bulk checks.
/// </summary>
[TestFixture]
public class NoteStateHandlersExpiryTests
{
    private const string Digest = "d41d8cd98f00b204e9800998ecf8427e";

    private static readonly DateTime Now = new(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc);

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_counts_leave_out_expired_notes_only_while_the_purge_is_on(bool enabled)
    {
        var repository = Substitute.For<INoteStateRepository>();
        var selection = new NoteSelection();

        await new CountNotesByStateQueryHandler(repository, Clock(), Switch(enabled))
            .Handle(new CountNotesByStateQuery(selection), CancellationToken.None);

        await repository.Received(1).CountByStateAsync(selection, Now, Arg.Any<CancellationToken>(), enabled);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Mark_all_shown_done_leaves_out_expired_notes_only_while_the_purge_is_on(bool enabled)
    {
        var repository = Substitute.For<INoteStateRepository>();
        var selection = new NoteSelection();

        await new MarkShownNotesDoneCommandHandler(repository, Clock(), Switch(enabled))
            .Handle(new MarkShownNotesDoneCommand(selection, NoteStateFilter.Open, 1, Digest, Now), CancellationToken.None);

        await repository.Received(1).MarkShownDoneAsync(
            selection, NoteStateFilter.Open, 1, Digest, Now, Now, Arg.Any<CancellationToken>(), enabled);
    }

    private static ManualTimeProvider Clock() => new(new DateTimeOffset(Now));

    private static IOptions<DistillOptions> Switch(bool enabled) => Options.Create(new DistillOptions { NotePurgeEnabled = enabled });
}
