// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class ListBulkMessagesQueryHandlerTests
{
    [Test]
    public async Task The_bulk_messages_are_read_with_the_fixed_limit_and_returned_unchanged()
    {
        var repository = Substitute.For<IMessageRepository>();
        var item = new BulkMessageItem(
            Guid.NewGuid(), Guid.NewGuid(), "Private", MessagePlatform.Mail, "Shop", "news@shop.example", "Weekly digest",
            new DateTime(2026, 11, 26, 7, 0, 0, DateTimeKind.Utc), true, false);
        repository.ListBulkAsync(PipelineDefaults.BulkListLimit, Arg.Any<CancellationToken>()).Returns([item]);
        var handler = new ListBulkMessagesQueryHandler(repository);

        var result = await handler.Handle(new ListBulkMessagesQuery(), CancellationToken.None);

        result.ShouldBe([item]);
        await repository.Received(1).ListBulkAsync(PipelineDefaults.BulkListLimit, Arg.Any<CancellationToken>());
    }
}
