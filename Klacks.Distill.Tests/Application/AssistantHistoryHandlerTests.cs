// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The two history requests over the mediator: the list returns the repository's rows as items in the order the repository gives them,
/// and the clear deletes everything. An item's string form shows the id and the role, never the text.
/// </summary>
[TestFixture]
public class AssistantHistoryHandlerTests
{
    private const string ContentMarker = "history-item-marker-8d14";

    [Test]
    public async Task The_list_returns_the_stored_messages_as_items_in_the_order_of_the_repository()
    {
        var first = new AssistantMessage { Id = Guid.NewGuid(), Role = AssistantRole.User, Content = "question", CreatedUtc = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc) };
        var second = new AssistantMessage { Id = Guid.NewGuid(), Role = AssistantRole.Assistant, Content = "answer", CreatedUtc = first.CreatedUtc.AddSeconds(5) };
        var repository = Substitute.For<IAssistantHistoryRepository>();
        repository.ListAsync(AssistantDefaults.MaxHistoryItemsRead, Arg.Any<CancellationToken>()).Returns([first, second]);

        var items = await new ListAssistantHistoryQueryHandler(repository).Handle(new ListAssistantHistoryQuery(), CancellationToken.None);

        items.ShouldBe(
            [
                new AssistantHistoryItem(first.Id, AssistantRole.User, "question", first.CreatedUtc),
                new AssistantHistoryItem(second.Id, AssistantRole.Assistant, "answer", second.CreatedUtc),
            ]);
    }

    [Test]
    public async Task The_clear_deletes_every_row()
    {
        var repository = Substitute.For<IAssistantHistoryRepository>();

        await new ClearAssistantHistoryCommandHandler(repository).Handle(new ClearAssistantHistoryCommand(), CancellationToken.None);

        await repository.Received(1).DeleteAllAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public void The_string_form_of_an_item_shows_the_id_and_the_role_but_no_text()
    {
        var id = Guid.NewGuid();

        var text = new AssistantHistoryItem(id, AssistantRole.Assistant, ContentMarker, DateTime.UnixEpoch).ToString();

        text.ShouldNotContain(ContentMarker);
        text.ShouldContain(id.ToString());
        text.ShouldContain(nameof(AssistantRole.Assistant));
    }
}
