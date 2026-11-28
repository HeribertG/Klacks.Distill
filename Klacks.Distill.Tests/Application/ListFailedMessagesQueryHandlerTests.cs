// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class ListFailedMessagesQueryHandlerTests
{
    [Test]
    public async Task The_failed_page_is_read_with_the_paging_and_returned_unchanged()
    {
        var repository = Substitute.For<IMessageRepository>();
        var item = new FailedMessageItem(
            Guid.NewGuid(), Guid.NewGuid(), "Private", MessagePlatform.Mail, "Anna", "anna@example.org", "Offer", new DateTime(2026, 11, 26, 7, 0, 0, DateTimeKind.Utc), 3,
            "7:11", MessageFailureReason.Other);
        var paging = new FailedListFilter { Page = 2, PageSize = 10 };
        var page = new PagedList<FailedMessageItem>([item], 11, 2, 10);
        repository.ListFailedAsync(paging, Arg.Any<CancellationToken>()).Returns(page);
        var handler = new ListFailedMessagesQueryHandler(repository);

        var result = await handler.Handle(new ListFailedMessagesQuery(paging), CancellationToken.None);

        result.ShouldBeSameAs(page);
        await repository.Received(1).ListFailedAsync(paging, Arg.Any<CancellationToken>());
    }
}
