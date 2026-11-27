// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class MicrosoftSignInsControllerStatusTests
{
    private const int Ok = 200;
    private const int Created = 201;
    private const int Accepted = 202;
    private const int BadRequest = 400;
    private const int NotFound = 404;
    private const int Conflict = 409;
    private const int Gone = 410;
    private const int PreconditionFailed = 412;
    private const int Unprocessable = 422;
    private const int FailedDependency = 424;
    private const int TooManyRequests = 429;
    private const int BadGateway = 502;

    private static readonly MicrosoftSignInStarted Started = new(Guid.NewGuid(), "CODE", "https://microsoft.com/devicelogin", DateTime.UtcNow, 5);

    private IMediator _mediator = null!;
    private MicrosoftSignInsController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _mediator = Substitute.For<IMediator>();
        _controller = new MicrosoftSignInsController(_mediator);
    }

    [Test]
    public async Task Every_start_result_has_its_own_status_code()
    {
        var expected = new Dictionary<StartMicrosoftSignInResult, int>
        {
            [StartMicrosoftSignInResult.Started] = Ok,
            [StartMicrosoftSignInResult.NotConfigured] = Conflict,
            [StartMicrosoftSignInResult.TooManyPending] = TooManyRequests,
            [StartMicrosoftSignInResult.MicrosoftUnavailable] = BadGateway,
            [StartMicrosoftSignInResult.UnknownAccount] = NotFound,
            [StartMicrosoftSignInResult.NotMicrosoftAccount] = BadRequest,
            [StartMicrosoftSignInResult.AccountAlreadyExists] = Unprocessable,
            [StartMicrosoftSignInResult.ClientRejected] = PreconditionFailed,
            [StartMicrosoftSignInResult.InvalidName] = BadRequest,
        };
        var actual = new Dictionary<StartMicrosoftSignInResult, int>();

        foreach (var result in Enum.GetValues<StartMicrosoftSignInResult>())
        {
            _mediator.Send(Arg.Any<IRequest<StartMicrosoftSignInOutcome>>(), Arg.Any<CancellationToken>())
                .Returns(new StartMicrosoftSignInOutcome(result, result == StartMicrosoftSignInResult.Started ? Started : null));
            actual[result] = StatusOf(await _controller.Renew(Guid.NewGuid(), CancellationToken.None));
        }

        actual.ShouldBe(expected, ignoreOrder: true);
        var renewResults = actual.Where(pair => pair.Key != StartMicrosoftSignInResult.InvalidName).ToList();
        renewResults.Select(pair => pair.Value).Distinct().Count().ShouldBe(renewResults.Count);
        var newAccountResults = actual.Where(pair => pair.Key != StartMicrosoftSignInResult.NotMicrosoftAccount).ToList();
        newAccountResults.Select(pair => pair.Value).Distinct().Count().ShouldBe(newAccountResults.Count);
    }

    [Test]
    public async Task Every_complete_result_has_its_own_status_code_except_the_two_kinds_of_not_found()
    {
        var expected = new Dictionary<CompleteMicrosoftSignInResult, int>
        {
            [CompleteMicrosoftSignInResult.Completed] = Created,
            [CompleteMicrosoftSignInResult.Pending] = Accepted,
            [CompleteMicrosoftSignInResult.Declined] = Conflict,
            [CompleteMicrosoftSignInResult.Expired] = Gone,
            [CompleteMicrosoftSignInResult.UnknownSignIn] = NotFound,
            [CompleteMicrosoftSignInResult.UnknownAccount] = NotFound,
            [CompleteMicrosoftSignInResult.Failed] = BadGateway,
            [CompleteMicrosoftSignInResult.MailboxRefusedLogin] = FailedDependency,
            [CompleteMicrosoftSignInResult.AccountAlreadyExists] = Unprocessable,
            [CompleteMicrosoftSignInResult.ClientRejected] = PreconditionFailed,
        };
        var actual = new Dictionary<CompleteMicrosoftSignInResult, int>();

        foreach (var result in Enum.GetValues<CompleteMicrosoftSignInResult>())
        {
            var accountId = result == CompleteMicrosoftSignInResult.Completed ? Guid.NewGuid() : (Guid?)null;
            _mediator.Send(Arg.Any<IRequest<CompleteMicrosoftSignInOutcome>>(), Arg.Any<CancellationToken>())
                .Returns(new CompleteMicrosoftSignInOutcome(result, accountId));
            actual[result] = StatusOf(await _controller.Complete(Guid.NewGuid(), CancellationToken.None));
        }

        actual.ShouldBe(expected, ignoreOrder: true);
        actual.Values.Distinct().Count().ShouldBe(actual.Count - 1);
    }

    [Test]
    public async Task A_completed_renewal_is_status_200_not_201()
    {
        _mediator.Send(Arg.Any<IRequest<CompleteMicrosoftSignInOutcome>>(), Arg.Any<CancellationToken>())
            .Returns(new CompleteMicrosoftSignInOutcome(CompleteMicrosoftSignInResult.Completed, Guid.NewGuid(), Renewed: true));

        var renewed = StatusOf(await _controller.Complete(Guid.NewGuid(), CancellationToken.None));

        renewed.ShouldBe(Ok);
    }

    private static int StatusOf(IActionResult result) => result switch
    {
        IStatusCodeActionResult { StatusCode: { } code } => code,
        _ => throw new InvalidOperationException(result.GetType().Name),
    };
}
