// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Api.Presentation.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The choose route reads every kind by its exact name itself: a value that is not exactly the name of a kind answers 400 under
/// <c>Kinds</c> and sends no command, even when the model validation did not run.
/// </summary>
[TestFixture]
public class ChannelSetupControllerChooseTests
{
    private const int BadRequest = 400;

    private IMediator _mediator = null!;
    private ServiceProvider _services = null!;
    private ChannelSetupController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _mediator = Substitute.For<IMediator>();
        _services = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();
        _controller = new ChannelSetupController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = _services } },
        };
    }

    [TearDown]
    public void TearDown() => _services.Dispose();

    [TestCase("7")]
    [TestCase("telegram")]
    [TestCase("Imap,Slack")]
    [TestCase(null)]
    public async Task A_value_that_is_no_exact_kind_answers_400_and_sends_nothing(string? value)
    {
        var answer = await _controller.Choose(new ChooseChannelsInput { Kinds = [value] }, CancellationToken.None);

        var problem = answer.ShouldBeAssignableTo<ObjectResult>()!;
        problem.StatusCode.ShouldBe(BadRequest);
        problem.Value.ShouldBeOfType<ValidationProblemDetails>().Errors.Keys.ShouldBe([ChannelSetupErrorTexts.KindsKey]);
        await _mediator.DidNotReceive().Send(Arg.Any<ChooseChannelsCommand>(), Arg.Any<CancellationToken>());
    }
}
