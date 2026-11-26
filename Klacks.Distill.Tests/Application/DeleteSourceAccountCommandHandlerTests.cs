// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class DeleteSourceAccountCommandHandlerTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task The_answer_of_the_repository_tells_whether_an_account_was_removed(bool removed)
    {
        var id = Guid.NewGuid();
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.RemoveAsync(id, Arg.Any<CancellationToken>()).Returns(removed);
        var handler = new DeleteSourceAccountCommandHandler(repository);

        var result = await handler.Handle(new DeleteSourceAccountCommand(id), CancellationToken.None);

        result.ShouldBe(removed);
        await repository.Received(1).RemoveAsync(id, Arg.Any<CancellationToken>());
    }
}
