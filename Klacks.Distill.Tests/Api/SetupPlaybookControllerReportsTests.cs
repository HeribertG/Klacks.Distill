// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Klacks.Distill.Api.Presentation.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// What the controllers of the add dialogs report to the run of a setup playbook: a new account of each kind, the connection test, the
/// Microsoft sign-in of a new mailbox and the link of a new device. A renewal, a re-link, the open links and a refused request of the
/// chat kinds report nothing.
/// </summary>
[TestFixture]
public class SetupPlaybookControllerReportsTests
{
    private IMediator _mediator = null!;
    private ISetupPlaybookRecorder _recorder = null!;

    [SetUp]
    public void SetUp()
    {
        _mediator = Substitute.For<IMediator>();
        _recorder = Substitute.For<ISetupPlaybookRecorder>();
    }

    private void Answers<TAnswer>(TAnswer answer) =>
        _mediator.Send(Arg.Any<IRequest<TAnswer>>(), Arg.Any<CancellationToken>()).Returns(answer);

    private static TController WithContext<TController>(TController controller) where TController : ControllerBase
    {
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        return controller;
    }

    [Test]
    public async Task A_new_password_mailbox_reports_a_saved_mail_account()
    {
        var controller = new SourceAccountsController(_mediator, _recorder);
        Answers(new CreateSourceAccountOutcome(CreateSourceAccountResult.Created, Guid.NewGuid()));

        await controller.Create(new SourceAccountInput(), CancellationToken.None);

        _recorder.Received(1).AccountSaved(SourceKind.Imap);
    }

    [Test]
    public async Task A_refused_password_mailbox_reports_nothing()
    {
        var controller = new SourceAccountsController(_mediator, _recorder);
        Answers(new CreateSourceAccountOutcome(CreateSourceAccountResult.AlreadyExists, null));

        await controller.Create(new SourceAccountInput(), CancellationToken.None);

        _recorder.ReceivedCalls().ShouldBeEmpty();
    }

    [Test]
    public async Task A_connection_test_reports_its_result_and_an_unknown_account_reports_nothing()
    {
        var controller = new SourceAccountsController(_mediator, _recorder);
        var id = Guid.NewGuid();
        var result = SourceConnectionTestResult.Failure(SourceConnectionTestKind.AuthenticationFailed);
        Answers<SourceConnectionTestResult?>(result);

        await controller.TestConnection(id, CancellationToken.None);

        _recorder.Received(1).ConnectionTested(id, result);
        _recorder.ClearReceivedCalls();
        Answers<SourceConnectionTestResult?>(null);

        await controller.TestConnection(id, CancellationToken.None);

        _recorder.ReceivedCalls().ShouldBeEmpty();
    }

    [Test]
    public async Task Only_the_microsoft_sign_in_of_a_new_mailbox_reports_its_start()
    {
        var controller = new MicrosoftSignInsController(_mediator, _recorder);
        Answers(new StartMicrosoftSignInOutcome(StartMicrosoftSignInResult.ClientRejected, null));

        await controller.Renew(Guid.NewGuid(), CancellationToken.None);
        await controller.StartOpenLinks(Guid.NewGuid(), CancellationToken.None);

        _recorder.ReceivedCalls().ShouldBeEmpty();

        await controller.Start(new MicrosoftSignInInput(), CancellationToken.None);

        _recorder.Received(1).MicrosoftStarted(StartMicrosoftSignInResult.ClientRejected);
    }

    [TestCase(CompleteMicrosoftSignInResult.Pending, false, true)]
    [TestCase(CompleteMicrosoftSignInResult.Declined, false, true)]
    [TestCase(CompleteMicrosoftSignInResult.Completed, false, true)]
    [TestCase(CompleteMicrosoftSignInResult.Completed, true, false)]
    public async Task A_finished_microsoft_sign_in_is_reported_unless_it_renewed_an_existing_mailbox(
        CompleteMicrosoftSignInResult result, bool renewed, bool reported)
    {
        var controller = new MicrosoftSignInsController(_mediator, _recorder);
        Answers(new CompleteMicrosoftSignInOutcome(result, Guid.NewGuid(), renewed));

        await controller.Complete(Guid.NewGuid(), CancellationToken.None);

        _recorder.ReceivedCalls().Count().ShouldBe(reported ? 1 : 0);
        if (reported)
        {
            _recorder.Received(1).MicrosoftCompleted(result);
        }
    }

    [Test]
    public async Task Only_the_link_of_a_new_device_reports_its_start()
    {
        var controller = new LinkedDeviceLinksController(_mediator, _recorder);
        Answers(StartLinkOutcome.Of(StartLinkResult.LinkPending));

        await controller.Relink(Guid.NewGuid(), new RelinkInput(), CancellationToken.None);

        _recorder.ReceivedCalls().ShouldBeEmpty();

        await controller.Start(new StartLinkInput(), CancellationToken.None);

        _recorder.Received(1).LinkStarted(StartLinkResult.LinkPending);
    }

    [Test]
    public async Task A_read_link_reports_its_phase_and_an_unknown_link_reports_nothing()
    {
        var controller = new LinkedDeviceLinksController(_mediator, _recorder);
        var link = Guid.NewGuid();
        Answers<LinkStatus?>(new LinkStatus(LinkPhase.Failed, null, null, DateTime.UtcNow, null, null, LinkFailureReason.Expired));

        await controller.Get(link, CancellationToken.None);

        _recorder.Received(1).LinkPolled(link, LinkPhase.Failed, LinkFailureReason.Expired);
        _recorder.ClearReceivedCalls();
        Answers<LinkStatus?>(null);

        await controller.Get(link, CancellationToken.None);

        _recorder.ReceivedCalls().ShouldBeEmpty();
    }

    [Test]
    public async Task A_new_slack_account_reports_a_saved_slack_account_and_a_refused_one_nothing()
    {
        var controller = new SlackAccountsController(_mediator, _recorder);
        Answers(new CreateSlackAccountOutcome(CreateSlackAccountResult.TokenRefused, null, [], null));

        await controller.Create(new SlackAccountInput(), CancellationToken.None);

        _recorder.ReceivedCalls().ShouldBeEmpty();
        Answers(new CreateSlackAccountOutcome(
            CreateSlackAccountResult.Created, new SlackAccountCreated(Guid.NewGuid(), "w", "d", "u"), [], null));

        await controller.Create(new SlackAccountInput(), CancellationToken.None);

        _recorder.Received(1).AccountSaved(SourceKind.Slack);
    }

    [Test]
    public async Task A_new_mastodon_account_reports_a_saved_mastodon_account_and_a_refused_one_nothing()
    {
        var controller = new MastodonAccountsController(_mediator, _recorder);
        Answers(new CreateMastodonAccountOutcome(CreateMastodonAccountResult.TokenRefused, null, null, null));

        await controller.Create(new MastodonAccountInput(), CancellationToken.None);

        _recorder.ReceivedCalls().ShouldBeEmpty();
        Answers(new CreateMastodonAccountOutcome(
            CreateMastodonAccountResult.Created, new MastodonAccountCreated(Guid.NewGuid(), "h", "a", true), null, null));

        await controller.Create(new MastodonAccountInput(), CancellationToken.None);

        _recorder.Received(1).AccountSaved(SourceKind.Mastodon);
    }

    [Test]
    public async Task A_new_hacker_news_account_reports_a_saved_hacker_news_account_and_a_refused_one_nothing()
    {
        var controller = new HackerNewsAccountsController(_mediator, _recorder);
        Answers(new CreateHackerNewsAccountOutcome(CreateHackerNewsAccountResult.UserNotFound, null));

        await controller.Create(new HackerNewsAccountInput(), CancellationToken.None);

        _recorder.ReceivedCalls().ShouldBeEmpty();
        Answers(new CreateHackerNewsAccountOutcome(
            CreateHackerNewsAccountResult.Created, new HackerNewsAccountCreated(Guid.NewGuid(), "u")));

        await controller.Create(new HackerNewsAccountInput(), CancellationToken.None);

        _recorder.Received(1).AccountSaved(SourceKind.HackerNews);
    }

    [TestCase(MisskeyWireWords.StatePending, false)]
    [TestCase(MisskeyWireWords.StateRenewed, false)]
    [TestCase(MisskeyWireWords.StateCreated, true)]
    public async Task Only_a_created_misskey_account_reports_a_saved_misskey_account(string state, bool reported)
    {
        var controller = new MisskeyAccountsController(_mediator, _recorder);
        Answers<MisskeyAuthorisationStatus?>(new MisskeyAuthorisationStatus(state));

        await controller.Poll(Guid.NewGuid(), CancellationToken.None);

        _recorder.ReceivedCalls().Count().ShouldBe(reported ? 1 : 0);
        if (reported)
        {
            _recorder.Received(1).AccountSaved(SourceKind.Misskey);
        }
    }

    [TestCase(DiscourseWireWords.StatePending, false)]
    [TestCase(DiscourseWireWords.StateRenewed, false)]
    [TestCase(DiscourseWireWords.StateCreated, true)]
    public async Task Only_a_created_discourse_account_reports_a_saved_discourse_account(string state, bool reported)
    {
        var controller = new DiscourseAccountsController(_mediator, _recorder);
        Answers<DiscourseAuthorisationStatus?>(new DiscourseAuthorisationStatus(state));

        await controller.Poll(Guid.NewGuid(), CancellationToken.None);

        _recorder.ReceivedCalls().Count().ShouldBe(reported ? 1 : 0);
        if (reported)
        {
            _recorder.Received(1).AccountSaved(SourceKind.Discourse);
        }
    }

    [TestCase(SubmitTelegramSignInResult.Created, true)]
    [TestCase(SubmitTelegramSignInResult.Renewed, false)]
    [TestCase(SubmitTelegramSignInResult.PasswordRequired, false)]
    public async Task Only_a_created_telegram_account_reports_a_saved_telegram_account(SubmitTelegramSignInResult result, bool reported)
    {
        var controller = WithContext(new TelegramSignInsController(_mediator, _recorder));
        Answers(new SubmitTelegramSignInOutcome(result, new TelegramSignInCompleted(Guid.NewGuid(), result == SubmitTelegramSignInResult.Renewed, "n")));

        await controller.SubmitCode(Guid.NewGuid(), new TelegramCodeInput(), CancellationToken.None);

        _recorder.ReceivedCalls().Count().ShouldBe(reported ? 1 : 0);
        if (reported)
        {
            _recorder.Received(1).AccountSaved(SourceKind.Telegram);
        }
    }
}
