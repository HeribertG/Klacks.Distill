// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The open-link route maps every refusal kind to the status of the route answer table with the body <c>{ kind }</c>, a resolved
/// link to 200 with <c>{ linkKind, url }</c>, a missing note to 404, and writes a capped Retry-After only for a throttle (D19, D20).
/// </summary>
[TestFixture]
public class NotesControllerOpenLinkStatusTests
{
    private const int Ok = 200;
    private const int NotFound = 404;
    private const int Conflict = 409;
    private const int Gone = 410;
    private const int PreconditionFailed = 412;
    private const int Unprocessable = 422;
    private const int FailedDependency = 424;
    private const int TooManyRequests = 429;
    private const int BadGateway = 502;
    private const string WebLink = "https://outlook.live.com/owa/?ItemID=AQMk&exvsurl=1&viewmodel=ReadMessageItem";

    private IMediator _mediator = null!;
    private NotesController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _mediator = Substitute.For<IMediator>();
        _controller = new NotesController(_mediator) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
    }

    [Test]
    public async Task Every_refusal_kind_has_the_status_of_the_answer_table_and_its_kind_as_body()
    {
        var expected = new Dictionary<MailOpenLinkRefusal, int>
        {
            [MailOpenLinkRefusal.MessageGone] = Gone,
            [MailOpenLinkRefusal.Ambiguous] = Conflict,
            [MailOpenLinkRefusal.OpenLinksNotSetUp] = PreconditionFailed,
            [MailOpenLinkRefusal.OpenLinksNeedRenewal] = PreconditionFailed,
            [MailOpenLinkRefusal.MailboxNeedsSignIn] = FailedDependency,
            [MailOpenLinkRefusal.MicrosoftNotConfigured] = FailedDependency,
            [MailOpenLinkRefusal.NoOpenLink] = Unprocessable,
            [MailOpenLinkRefusal.NotMailNote] = Unprocessable,
            [MailOpenLinkRefusal.GraphThrottled] = TooManyRequests,
            [MailOpenLinkRefusal.MicrosoftUnavailable] = BadGateway,
            [MailOpenLinkRefusal.MicrosoftAnswerRefused] = BadGateway,
            [MailOpenLinkRefusal.MicrosoftAppRejected] = FailedDependency,
        };
        var actual = new Dictionary<MailOpenLinkRefusal, int>();

        foreach (var refusal in Enum.GetValues<MailOpenLinkRefusal>())
        {
            AnswerIs(ResolveMailOpenLinkOutcome.Refused(refusal));
            var answer = await _controller.ResolveOpenLink(Guid.NewGuid(), CancellationToken.None);
            answer.ShouldBeAssignableTo<ObjectResult>()!.Value.ShouldBe(new MailOpenLinkRefused(refusal));
            actual[refusal] = StatusOf(answer);
        }

        actual.ShouldBe(expected, ignoreOrder: true);
    }

    [Test]
    public async Task A_resolved_link_is_200_with_its_kind_and_address_and_a_missing_note_is_404()
    {
        AnswerIs(ResolveMailOpenLinkOutcome.Resolved(NoteOpenLink.Direct(NoteOpenLinkKind.Exact, WebLink)));
        var resolved = await _controller.ResolveOpenLink(Guid.NewGuid(), CancellationToken.None);
        AnswerIs(ResolveMailOpenLinkOutcome.NotFound());
        var missing = await _controller.ResolveOpenLink(Guid.NewGuid(), CancellationToken.None);

        StatusOf(resolved).ShouldBe(Ok);
        resolved.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(new MailOpenLinkResolved(NoteOpenLinkKind.Exact, WebLink));
        StatusOf(missing).ShouldBe(NotFound);
        missing.ShouldBeOfType<NotFoundResult>();
    }

    [TestCase(99999, "3600")]
    [TestCase(0, "1")]
    [TestCase(20, "20")]
    public async Task A_throttle_writes_a_capped_retry_after(int seconds, string header)
    {
        AnswerIs(ResolveMailOpenLinkOutcome.Refused(MailOpenLinkRefusal.GraphThrottled, seconds));

        await _controller.ResolveOpenLink(Guid.NewGuid(), CancellationToken.None);

        _controller.Response.Headers.RetryAfter.ToString().ShouldBe(header);
    }

    [Test]
    public async Task A_throttle_without_a_known_wait_and_any_other_refusal_write_no_retry_after()
    {
        AnswerIs(ResolveMailOpenLinkOutcome.Refused(MailOpenLinkRefusal.GraphThrottled));
        await _controller.ResolveOpenLink(Guid.NewGuid(), CancellationToken.None);
        AnswerIs(ResolveMailOpenLinkOutcome.Refused(MailOpenLinkRefusal.MicrosoftUnavailable, 30));
        await _controller.ResolveOpenLink(Guid.NewGuid(), CancellationToken.None);

        _controller.Response.Headers.ContainsKey("Retry-After").ShouldBeFalse();
    }

    private void AnswerIs(ResolveMailOpenLinkOutcome outcome) =>
        _mediator.Send(Arg.Any<IRequest<ResolveMailOpenLinkOutcome>>(), Arg.Any<CancellationToken>()).Returns(outcome);

    private static int StatusOf(IActionResult result) => result switch
    {
        IStatusCodeActionResult { StatusCode: { } code } => code,
        _ => throw new InvalidOperationException(result.GetType().Name),
    };
}
